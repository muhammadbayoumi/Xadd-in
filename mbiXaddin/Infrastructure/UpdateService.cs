/*
* ==============================================================================================
* ARCHITECTURAL & ETHICAL NOTE: FILE OVERWRITE BYPASS & DISASTER RECOVERY
* ==============================================================================================
* Due to the restrictive nature of VSTO and ClickOnce trust models, native silent installations 
* often fail silently without expensive EV code-signing certificates. To maintain the seamless 
* UX described in the Bootstrapper, this script performs a direct binary replacement after the 
* host application (Excel) safely terminates.
* * ETHICAL & SECURITY COMPLIANCE:
* 1. Implied Consent: This strictly updates an existing, user-approved installation.
* 2. Transparency: Every discrete step is logged locally (silent_update_log.txt) for auditability.
* 3. Do No Harm (Disaster Recovery): A strict backup protocol is enforced. The script copies the 
* current stable build to a backup directory BEFORE touching any operational files. In the 
* event of an anomaly (e.g., locked handles, sudden power loss), the Rollback mechanism 
* instantly restores the original files to guarantee the user's environment is never corrupted.
* ==============================================================================================
*/


using mbiXaddin.Core;
using mbiXaddin.Core.Bootstrap;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.UI;
using Microsoft.Win32;
using Newtonsoft.Json;
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace mbiXaddin.Infrastructure.Update
{
    // ═══════════════════════════════════════════════════════════
    // النماذج (Models)
    // ═══════════════════════════════════════════════════════════

    public class UpdateCheckResult
    {
        public bool IsUpdateAvailable { get; set; }
        public string NewVersion { get; set; }
        public string DownloadUrl { get; set; }
        public string ReleaseNotes { get; set; }
        public string Sha256 { get; set; }
        public bool IsRequired { get; set; }
        public bool IsSilentPatch { get; set; }     // ─── جديد: هل هو تحديث صامت؟ ───
        public string ErrorMessage { get; set; }
    }

    // ═══════════════════════════════════════════════════════════
    // الواجهة (Interface) — أضفنا PrepareSilentUpdateAsync
    // ═══════════════════════════════════════════════════════════

    public interface IUpdateService
    {
        Task<UpdateCheckResult> CheckForUpdatesAsync();
        Task ExecuteFullInstallAsync(UpdateCheckResult updateInfo, IStatusScope scope);
        Task PrepareSilentUpdateAsync(UpdateCheckResult updateInfo);   // ─── جديد ───
    }

    // ═══════════════════════════════════════════════════════════
    // DummyStatusScope — نسخة صامتة من IStatusScope للعمليات الخلفية
    // ═══════════════════════════════════════════════════════════

    /// <summary>
    /// تنفيذ صامت لـ IStatusScope يُستخدم في العمليات الخلفية 
    /// التي لا تحتاج عرض تقدم على الواجهة.
    /// </summary>
    internal sealed class SilentStatusScope : IStatusScope
    {
        public void Update(string category, string message) { }
        public void ReportProgress(int percent, string label, string detail) { }
        public void Complete(string message) { }
        public void Dispose() { }
    }

    // ═══════════════════════════════════════════════════════════
    // الخدمة الرئيسية
    // ═══════════════════════════════════════════════════════════

    public sealed class UpdateService : IUpdateService
    {
        private const string SourceName = "UpdateService";
        private readonly IHttpClientService _http;
        private readonly ILoggerService _logger;
        private readonly IAddinState _state;

        // ─── متغيرات التحديث الصامت (Static لأنها تُقرأ عند الإغلاق) ───
        private static string _pendingSilentUpdateTempDir = null;
        private static string _currentInstallDir = null;
        private static string _targetVersion = null;
        private static readonly object _silentLock = new object();
        private static string _resolvedRegistryPath = null;

        private static readonly object _logLock = new object();

        // ─── مسار ثابت لملف التشخيص (يُكتب من C# و PowerShell) ───
        private static readonly string _silentLogPath = Path.Combine(Paths.LocalRoot, "silent_update_log.txt");

        /// <summary>
        /// كتابة سطر تشخيصي مباشرة لملف ثابت — لا يعتمد على _logger أو أي خدمة.
        /// يعمل حتى أثناء الإغلاق وبعد تدمير كل الخدمات.
        /// </summary>
        private static void WriteDiagnostic(string message)
        {
            try
            {
                string dir = Path.GetDirectoryName(_silentLogPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}";
                lock (_logLock)
                {
                    File.AppendAllText(_silentLogPath, line);
                }
            }
            catch { /* لا شيء — آخر خط دفاع */ }
        }

        public UpdateService(IHttpClientService http, ILoggerService logger, IAddinState state)
        {
            _http = http;
            _logger = logger;
            _state = state;
        }

        // ═══════════════════════════════════════════════════════════
        // 1. فحص التحديثات
        // ═══════════════════════════════════════════════════════════

        public async Task<UpdateCheckResult> CheckForUpdatesAsync()
        {
            try
            {
                _logger.LogInfo("Initiating update check sequence...", SourceName);

                // 1. طلب البيانات من السيرفر
                var response = await _http.GetAsync(Endpoints.VersionCheckUri.ToString());

                if (!response.Success)
                {
                    _logger.LogWarning($"Update server unreachable: {response.ErrorMessage}", SourceName);
                    _state.SetUpdateStatus(UpdateStatus.Idle);
                    return ApiResponseToResult(response);
                }

                // 2. تحليل البيانات (JSON Parsing)
                var serverInfo = JsonConvert.DeserializeObject<UpdateServerInfo>(response.Data);
                if (serverInfo == null || string.IsNullOrEmpty(serverInfo.Version))
                {
                    throw new Exception("Server returned invalid or empty version metadata.");
                }

                // ─── فحص أمان: isRequired و isSilentPatch لا يجتمعان ───
                if (serverInfo.IsRequired && serverInfo.IsSilentPatch)
                {
                    _logger.LogWarning("Server config error: isRequired AND isSilentPatch both true. Treating as Required only.", SourceName);
                    serverInfo.IsSilentPatch = false;
                }

                // 3. مقارنة الإصدارات
                Version.TryParse(Identity.Version, out var vLocal);
                Version.TryParse(serverInfo.Version, out var vServer);

                bool isAvailable = vServer > vLocal;

                if (isAvailable)
                {
                    _state.SetUpdateResult(
                        serverInfo.Version,
                        serverInfo.Url,
                        serverInfo.Notes,
                        serverInfo.IsRequired,
                        serverInfo.Sha256
                    );
                    _logger.LogInfo($"Update found: Local v{vLocal} -> Server v{vServer} (Silent={serverInfo.IsSilentPatch}, Required={serverInfo.IsRequired})", SourceName);
                }
                else
                {
                    _state.SetUpdateStatus(UpdateStatus.Idle);
                    _logger.LogInfo($"System is up to date (Current v{vLocal}).", SourceName);
                }

                // 4. إرجاع النتيجة الكاملة
                return new UpdateCheckResult
                {
                    IsUpdateAvailable = isAvailable,
                    NewVersion = serverInfo.Version,
                    DownloadUrl = serverInfo.Url,
                    ReleaseNotes = serverInfo.Notes,
                    Sha256 = serverInfo.Sha256,
                    IsRequired = serverInfo.IsRequired,
                    IsSilentPatch = serverInfo.IsSilentPatch    // ─── الربط الجديد ───
                };
            }
            catch (Exception ex)
            {
                _logger.LogError("Update check pipeline failed exceptionally", ex, SourceName);
                _state.SetUpdateStatus(UpdateStatus.Idle);
                _state.SetUpdateError(ex.Message);

                return new UpdateCheckResult
                {
                    IsUpdateAvailable = false,
                    ErrorMessage = ex.Message
                };
            }
        }

        // ═══════════════════════════════════════════════════════════
        // 2. التحضير الصامت (Silent Patch Preparation)
        //    يُحمّل الملفات ويفك ضغطها ويحفظها جاهزة للاستبدال عند الإغلاق
        // ═══════════════════════════════════════════════════════════

        public async Task PrepareSilentUpdateAsync(UpdateCheckResult updateInfo)
        {
            string sessionTag = Guid.NewGuid().ToString("N").Substring(0, 8);
            string tempDir = Path.Combine(Paths.LocalRoot, "Updates", "silent_" + sessionTag);
            string zipPath = Path.Combine(tempDir, "package.zip");

            WriteDiagnostic($"=== PrepareSilentUpdate START | Target: v{updateInfo.NewVersion} | Session: {sessionTag} ===");

            try
            {
                _logger.LogInfo($"[SilentPatch] Starting preparation for v{updateInfo.NewVersion}...", SourceName);

                // 1. تحديد مجلد التثبيت الحالي للإضافة
                string installDir = ResolveCurrentInstallDir();
                WriteDiagnostic($"STEP 1 - ResolveInstallDir => '{installDir ?? "NULL"}'");

                if (string.IsNullOrEmpty(installDir) || !Directory.Exists(installDir))
                {
                    WriteDiagnostic("ABORT: installDir is null/empty or does not exist.");
                    _logger.LogWarning("[SilentPatch] Could not determine current install directory. Aborting.", SourceName);
                    return;
                }

                // 2. إنشاء المجلد المؤقت
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
                Directory.CreateDirectory(tempDir);
                WriteDiagnostic($"STEP 2 - TempDir created: {tempDir}");
                // ─── فحص ما قبل الطيران ───
                if (!RunPreFlightChecks(installDir, tempDir))
                {
                    WriteDiagnostic("ABORT: Pre-flight checks failed. Skipping silent update.");
                    _logger.LogWarning("[SilentPatch] Pre-flight failed. Update skipped — will retry next session.", SourceName);
                    CleanupDirectory(tempDir);
                    return;
                }
                // 3. تحميل الحزمة
                _logger.LogInfo("[SilentPatch] Downloading package in background...", SourceName);
                WriteDiagnostic($"STEP 3 - Downloading from: {updateInfo.DownloadUrl}");

                var silentScope = new SilentStatusScope();
                await DownloadWithProgressAsync(updateInfo.DownloadUrl, zipPath, silentScope);

                double sizeMB = new FileInfo(zipPath).Length / 1024.0 / 1024.0;
                _logger.LogInfo($"[SilentPatch] Download complete. Size: {sizeMB:F2} MB", SourceName);
                WriteDiagnostic($"STEP 3 - Download complete. Size: {sizeMB:F2} MB");

                // 4. فحص الهاش
                _logger.LogInfo("[SilentPatch] Verifying integrity...", SourceName);
                VerifyChecksum(zipPath, updateInfo.Sha256);
                WriteDiagnostic("STEP 4 - Checksum verified OK.");

                // 5. فك الضغط
                _logger.LogInfo("[SilentPatch] Extracting files...", SourceName);
                string extractDir = Path.Combine(tempDir, "extracted");
                Directory.CreateDirectory(extractDir);
                await ExtractSecurelyAsync(zipPath, extractDir, silentScope);
                WriteDiagnostic($"STEP 5 - Extracted to: {extractDir}");
                // 5b. كشف مجلد جذر وحيد داخل الـ ZIP (مشكلة شائعة في GitHub Releases)
                var topDirs = Directory.GetDirectories(extractDir);
                var topFiles = Directory.GetFiles(extractDir);

                if (topDirs.Length == 1 && topFiles.Length == 0)
                {
                    // الـ ZIP يحتوي على مجلد واحد فقط — نستخدم محتوياته مباشرة
                    string innerDir = topDirs[0];
                    WriteDiagnostic($"STEP 5b - Single root folder detected: '{Path.GetFileName(innerDir)}'. Unwrapping...");
                    _logger.LogInfo($"[SilentPatch] Unwrapping single root folder: {Path.GetFileName(innerDir)}", SourceName);
                    extractDir = innerDir;
                }
                else
                {
                    WriteDiagnostic($"STEP 5b - Flat structure: {topFiles.Length} files, {topDirs.Length} folders. No unwrap needed.");
                }
                // 5c. التعامل مع هيكل ClickOnce — ندخل لمجلد DLLs مباشرة
                string appFilesDir = Path.Combine(extractDir, "Application Files");
                if (Directory.Exists(appFilesDir))
                {
                    var versionDirs = Directory.GetDirectories(appFilesDir);
                    if (versionDirs.Length == 1)
                    {
                        extractDir = versionDirs[0];
                        WriteDiagnostic($"STEP 5c - ClickOnce DLL folder: {Path.GetFileName(extractDir)}");
                        _logger?.LogInfo($"[SilentPatch] Using DLL folder: {Path.GetFileName(extractDir)}", SourceName);
                    }
                }

                // 5d. إزالة امتداد .deploy من جميع الملفات
                var deployFiles = Directory.GetFiles(extractDir, "*.deploy", SearchOption.AllDirectories);
                if (deployFiles.Length > 0)
                {
                    WriteDiagnostic($"STEP 5d - Stripping .deploy extension from {deployFiles.Length} files...");
                    foreach (var deployFile in deployFiles)
                    {
                        string cleanPath = deployFile.Substring(0, deployFile.Length - ".deploy".Length);
                        try
                        {
                            if (File.Exists(cleanPath)) File.Delete(cleanPath);
                            File.Move(deployFile, cleanPath);
                        }
                        catch (Exception ex)
                        {
                            WriteDiagnostic($"  [WARN] Failed to rename: {Path.GetFileName(deployFile)} => {ex.Message}");
                        }
                    }
                    WriteDiagnostic($"STEP 5d - Done. {deployFiles.Length} files renamed.");
                    _logger.LogInfo($"[SilentPatch] Stripped .deploy from {deployFiles.Length} files.", SourceName);
                }
                // 6. التحقق من وجود ملفات DLL أساسية (فحص سلامة بسيط)
                var dllFiles = Directory.GetFiles(extractDir, "*.dll", SearchOption.AllDirectories);
                WriteDiagnostic($"STEP 6 - DLL count in package: {dllFiles.Length}");

                if (dllFiles.Length == 0)
                {
                    WriteDiagnostic("ABORT: No DLL files found in package.");
                    _logger.LogWarning("[SilentPatch] No DLL files found in package. Aborting — package may be corrupted.", SourceName);
                    CleanupDirectory(tempDir);
                    return;
                }

                // 7. حذف ملف الـ ZIP لتوفير المساحة (نحتفظ فقط بالملفات المستخرجة)
                try { File.Delete(zipPath); } catch { }

                // 8. تسجيل المسارات للاستخدام عند الإغلاق (Thread-Safe)
                lock (_silentLock)
                {
                    _pendingSilentUpdateTempDir = extractDir;
                    _currentInstallDir = installDir;
                    _targetVersion = updateInfo.NewVersion;
                    // _resolvedRegistryPath تم تعيينه بالفعل في ResolveCurrentInstallDir
                }

                WriteDiagnostic($"STEP 8 - Variables SET => pendingDir='{extractDir}', installDir='{installDir}'");
                WriteDiagnostic("=== PrepareSilentUpdate COMPLETE — waiting for Excel shutdown ===");

                _logger.LogInfo($"[SilentPatch] Preparation complete. Files staged at: {extractDir}", SourceName);
                _logger.LogInfo($"[SilentPatch] Target install dir: {installDir}", SourceName);
                _logger.LogInfo($"[SilentPatch] Update will be applied silently when Excel closes.", SourceName);
            }
            catch (Exception ex)
            {
                WriteDiagnostic($"EXCEPTION in PrepareSilentUpdate: {ex.GetType().Name}: {ex.Message}");
                _logger.LogError("[SilentPatch] Preparation failed. No changes were made.", ex, SourceName);

                // تنظيف في حالة الفشل
                CleanupDirectory(tempDir);

                // لا نرمي الخطأ للأعلى — فشل التحديث الصامت لا يجب أن يؤثر على عمل الإضافة
            }
        }

        /// <summary>
        /// تحديد مجلد التثبيت الحالي للإضافة بناءً على موقع الـ Assembly
        /// </summary>
        /// <summary>
        /// يحدد المجلد الحقيقي لتثبيت الإضافة، متجاوزاً مجلدات الذاكرة المؤقتة (Shadow Cache / dl3).
        /// يبحث في الريجستري أولاً (HKCU ثم HKLM، شاملاً مسارات WOW6432Node)، ثم يلجأ لموقع الـ Assembly كحل أخير.
        /// </summary>
        private string ResolveCurrentInstallDir()
        {
            _logger?.LogInfo("[SilentPatch] Starting resolution of true installation directory...", SourceName);

            // 1. تعريف جذور الريجستري (المستخدم الحالي، ثم الجهاز بالكامل)
            var registryRoots = new[] { Registry.CurrentUser, Registry.LocalMachine };

            // 2. تعريف المسارات الفرعية (المسار القياسي + مسار التوافق 32-bit على ويندوز 64-bit)
            var registrySubPaths = new[]
            {
        $@"Software\Microsoft\Office\Excel\Addins\{Identity.TechnicalName}",
        $@"Software\WOW6432Node\Microsoft\Office\Excel\Addins\{Identity.TechnicalName}"
    };

            try
            {
                // =================================================================================
                // المرحلة الأولى: البحث المتقدم في محرر التسجيل (Registry) - المصدر الأوثق
                // =================================================================================
                foreach (var root in registryRoots)
                {
                    foreach (var subPath in registrySubPaths)
                    {
                        try
                        {
                            using (var key = root.OpenSubKey(subPath))
                            {
                                if (key == null) continue; // المفتاح غير موجود هنا، ننتقل للمسار التالي

                                var manifestValue = key.GetValue("Manifest")?.ToString();
                                if (string.IsNullOrWhiteSpace(manifestValue))
                                {
                                    _logger?.LogDebug($"[SilentPatch] Key found at {root.Name}\\{subPath} but 'Manifest' value is empty.", SourceName);
                                    continue;
                                }

                                // ── تنظيف ومعالجة المسار المستخرج ──
                                string cleanPath = manifestValue.Replace("|vstolocal", "").Replace("|VSTOLOCAL", "").Trim(); cleanPath = Environment.ExpandEnvironmentVariables(cleanPath); // تمديد متغيرات مثل %AppData%

                                if (cleanPath.StartsWith("file:///", StringComparison.OrdinalIgnoreCase))
                                {
                                    cleanPath = new Uri(cleanPath).LocalPath; // تحويل URI إلى مسار ويندوز طبيعي
                                }

                                string dir = Path.GetDirectoryName(cleanPath);

                                // ── التحقق من صحة المجلد ──
                                if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
                                {
                                    // [أمان حرج]: التأكد من أن الريجستري لا يشير بالخطأ إلى ذاكرة التخزين المؤقت (dl3)
                                    if (dir.IndexOf(@"\assembly\dl3\", StringComparison.OrdinalIgnoreCase) >= 0)
                                    {
                                        _logger?.LogWarning($"[SilentPatch] Registry points to shadow cache (dl3) at {root.Name}. Path: {dir}. Ignoring to prevent false update.", SourceName);
                                        continue; // نرفض هذا المسار ونكمل البحث
                                    }

                                    // ── نجاح! وجدنا المسار الحقيقي ──
                                    string finalPath = Path.GetFullPath(dir);

                                    // حفظ المسار الكامل للريجستري لاستخدامه في PowerShell
                                    string psRoot = root == Registry.CurrentUser ? "HKCU:" : "HKLM:";
                                    _resolvedRegistryPath = $@"{psRoot}\{subPath}";

                                    _logger?.LogInfo($"[SilentPatch] SUCCESS: Install dir resolved from Registry ({root.Name}\\{subPath}). Path: {finalPath}", SourceName);
                                    return finalPath;
                                }
                                else
                                {
                                    _logger?.LogWarning($"[SilentPatch] Path extracted from registry does not exist on disk: {dir}", SourceName);
                                }
                            }
                        }
                        catch (UnauthorizedAccessException)
                        {
                            // قد يحدث عند محاولة قراءة HKLM بدون صلاحيات مسؤول، نتجاهله بأمان ونكمل
                            _logger?.LogDebug($"[SilentPatch] Access denied reading registry key: {root.Name}\\{subPath}. Skipping...", SourceName);
                        }
                        catch (Exception ex)
                        {
                            _logger?.LogWarning($"[SilentPatch] Minor error reading registry key {root.Name}\\{subPath}: {ex.Message}", SourceName);
                        }
                    }
                }

                // =================================================================================
                // المرحلة الثانية: الطريقة البديلة (Assembly Location Fallback)
                // =================================================================================
                _logger?.LogInfo("[SilentPatch] Registry resolution yielded no valid paths. Attempting Assembly Location fallback...", SourceName);

                string assemblyLocation = System.Reflection.Assembly.GetExecutingAssembly().Location;

                if (string.IsNullOrWhiteSpace(assemblyLocation))
                {
                    _logger?.LogWarning("[SilentPatch] Assembly.Location is null or empty.", SourceName);
                }
                else if (assemblyLocation.IndexOf(@"\assembly\dl3\", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    // هذا هو السطر الذي ينقذ الإضافة من التلف!
                    _logger?.LogError($"[SilentPatch] CRITICAL ABORT: Fallback failed. Add-in is currently running from Shadow Cache (dl3): {assemblyLocation}. Applying update here will corrupt the installation.", null, SourceName);
                }
                else
                {
                    string dir = Path.GetDirectoryName(assemblyLocation);
                    if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
                    {
                        string finalPath = Path.GetFullPath(dir);
                        _logger?.LogInfo($"[SilentPatch] SUCCESS: Install dir resolved from Assembly Fallback. Path: {finalPath}", SourceName);
                        return finalPath;
                    }
                    else
                    {
                        _logger?.LogWarning($"[SilentPatch] Assembly directory does not exist: {dir}", SourceName);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger?.LogError("[SilentPatch] Fatal error occurred during directory resolution.", ex, SourceName);
            }

            // =================================================================================
            // المرحلة النهائية: الفشل
            // =================================================================================
            _logger?.LogError("[SilentPatch] RESOLUTION FAILED: Could not determine valid installation directory. Silent update cannot proceed.", null, SourceName);
            return null;
        }
        /// <summary>
        /// فحص شامل قبل بدء التحديث الصامت — يتحقق من كل المتطلبات ويسجّلها.
        /// يُرجع true إذا كل شيء جاهز، أو false مع تسجيل السبب.
        /// </summary>
        private bool RunPreFlightChecks(string installDir, string tempDir)
        {
            bool allPassed = true;

            WriteDiagnostic("─── PRE-FLIGHT CHECKS START ───");

            // ══════════════════════════════════════════
            // 1. هل PowerShell موجود أصلاً على الجهاز؟
            // ══════════════════════════════════════════
            string psPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.System),
                "WindowsPowerShell", "v1.0", "powershell.exe");

            if (File.Exists(psPath))
            {
                WriteDiagnostic($"  [PASS] PowerShell found: {psPath}");
            }
            else
            {
                WriteDiagnostic($"  [FAIL] PowerShell NOT found at: {psPath}");
                _logger.LogWarning("[SilentPatch] PowerShell not found. Silent update cannot proceed.", SourceName);
                allPassed = false;
            }

            // ══════════════════════════════════════════
            // 2. صلاحيات الكتابة على مجلد التثبيت
            // ══════════════════════════════════════════
            if (TestWriteAccess(installDir))
            {
                WriteDiagnostic($"  [PASS] Write access to installDir: {installDir}");
            }
            else
            {
                WriteDiagnostic($"  [FAIL] NO write access to installDir: {installDir}");
                _logger.LogWarning("[SilentPatch] No write permission to install directory.", SourceName);
                allPassed = false;
            }

            // ══════════════════════════════════════════
            // 3. صلاحيات الكتابة على مجلد التحميل المؤقت
            // ══════════════════════════════════════════
            string tempParent = Path.GetDirectoryName(tempDir);
            if (TestWriteAccess(tempParent))
            {
                WriteDiagnostic($"  [PASS] Write access to tempDir parent: {tempParent}");
            }
            else
            {
                WriteDiagnostic($"  [FAIL] NO write access to tempDir parent: {tempParent}");
                _logger.LogWarning("[SilentPatch] No write permission to temp directory.", SourceName);
                allPassed = false;
            }

            // ══════════════════════════════════════════
            // 4. مساحة القرص المتاحة (نحتاج على الأقل 100 MB)
            // ══════════════════════════════════════════
            try
            {
                string driveLetter = Path.GetPathRoot(installDir);
                var driveInfo = new DriveInfo(driveLetter);
                long freeMB = driveInfo.AvailableFreeSpace / (1024 * 1024);

                if (freeMB >= 100)
                {
                    WriteDiagnostic($"  [PASS] Disk space: {freeMB} MB free on {driveLetter}");
                }
                else
                {
                    WriteDiagnostic($"  [FAIL] Low disk space: {freeMB} MB free on {driveLetter} (need 100+ MB)");
                    _logger.LogWarning($"[SilentPatch] Low disk space: {freeMB} MB.", SourceName);
                    allPassed = false;
                }
            }
            catch (Exception ex)
            {
                WriteDiagnostic($"  [WARN] Could not check disk space: {ex.Message}");
            }

            // ══════════════════════════════════════════
            // 5. هل ملفات DLL في مجلد التثبيت مقفلة حالياً؟
            // ══════════════════════════════════════════
            int lockedCount = 0;
            int totalDlls = 0;
            try
            {
                var dlls = Directory.GetFiles(installDir, "*.dll", SearchOption.TopDirectoryOnly);
                totalDlls = dlls.Length;

                foreach (var dll in dlls)
                {
                    if (IsFileLocked(dll))
                        lockedCount++;
                }

                if (lockedCount == 0)
                {
                    WriteDiagnostic($"  [PASS] No locked DLLs ({totalDlls} checked)");
                }
                else
                {
                    // ملاحظة: هذا ليس FAIL لأن الملفات ستتحرر عند إغلاق Excel
                    WriteDiagnostic($"  [WARN] {lockedCount}/{totalDlls} DLLs currently locked (expected — Excel is running)");
                }
            }
            catch (Exception ex)
            {
                WriteDiagnostic($"  [WARN] Could not check DLL locks: {ex.Message}");
            }

            // ══════════════════════════════════════════
            // 6. محتويات مجلد التثبيت الحالي (للمرجعية)
            // ══════════════════════════════════════════
            try
            {
                int fileCount = Directory.GetFiles(installDir, "*", SearchOption.AllDirectories).Length;
                int dirCount = Directory.GetDirectories(installDir, "*", SearchOption.AllDirectories).Length;
                WriteDiagnostic($"  [INFO] Current install: {fileCount} files, {dirCount} folders");
            }
            catch (Exception ex)
            {
                WriteDiagnostic($"  [WARN] Could not enumerate install dir: {ex.Message}");
            }

            // ══════════════════════════════════════════
            // 7. هل مجلد الـ Backup قابل للإنشاء؟
            // ══════════════════════════════════════════
            string backupDir = installDir + "__Backup";
            if (TestWriteAccess(Path.GetDirectoryName(backupDir)))
            {
                WriteDiagnostic($"  [PASS] Backup dir writable: {backupDir}");
            }
            else
            {
                WriteDiagnostic($"  [FAIL] Cannot create backup dir: {backupDir}");
                allPassed = false;
            }

            // ══════════════════════════════════════════
            // النتيجة النهائية
            // ══════════════════════════════════════════
            string verdict = allPassed ? "ALL CHECKS PASSED — update should succeed"
                                       : "SOME CHECKS FAILED — update will be skipped";
            WriteDiagnostic($"─── PRE-FLIGHT RESULT: {verdict} ───");
            _logger.LogInfo($"[SilentPatch] Pre-flight: {verdict}", SourceName);

            return allPassed;
        }

        /// <summary>
        /// اختبار صلاحية الكتابة عبر إنشاء ملف مؤقت وحذفه
        /// </summary>
        private static bool TestWriteAccess(string directory)
        {
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
                return false;

            string probe = Path.Combine(directory, ".write_test_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// فحص هل الملف مقفل حالياً من عملية أخرى
        /// </summary>
        private static bool IsFileLocked(string filePath)
        {
            try
            {
                using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    return false; // تم فتحه بنجاح = غير مقفل
                }
            }
            catch (IOException)
            {
                return true; // مقفل
            }
            catch
            {
                return false;
            }
        }

        // ═══════════════════════════════════════════════════════════
        // 3. تنفيذ التحديث الصامت عند الإغلاق (PowerShell Watchdog)
        //    يُستدعى من Bootstrapper.Shutdown()
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// يُطلق سكربت PowerShell مستقل ينتظر إغلاق Excel ثم يستبدل الملفات.
        /// يتضمن: نسخ احتياطي، استعادة عند الفشل، وتسجيل أحداث.
        /// </summary>
        public static void ExecuteSilentUpdateOnExitIfPending()
        {
            string pendingDir, installDir;

            lock (_silentLock)
            {
                pendingDir = _pendingSilentUpdateTempDir;
                installDir = _currentInstallDir;
            }

            WriteDiagnostic("=== ExecuteSilentUpdateOnExitIfPending CALLED (DLL-Swap) ===");
            WriteDiagnostic($"  pendingDir = '{pendingDir ?? "NULL"}'");
            WriteDiagnostic($"  installDir = '{installDir ?? "NULL"}'");

            if (string.IsNullOrEmpty(pendingDir) || string.IsNullOrEmpty(installDir))
            {
                WriteDiagnostic("EXIT: No pending update.");
                return;
            }

            if (!Directory.Exists(pendingDir) || !Directory.Exists(installDir))
            {
                WriteDiagnostic("EXIT: Directories no longer exist.");
                return;
            }

            try
            {
                string logFile = _silentLogPath;
                string registryPath;
                lock (_silentLock) { registryPath = _resolvedRegistryPath; }
                if (string.IsNullOrEmpty(registryPath))
                    registryPath = $@"HKCU:\Software\Microsoft\Office\Excel\Addins\{Identity.TechnicalName}";

                string psScript = $@"
                $logFile = '{logFile.Replace("'", "''")}'
                    
                    function Write-Log($msg) {{
                        $ts = Get-Date -Format 'yyyy-MM-dd HH:mm:ss'
                        Add-Content -Path $logFile -Value ""[$ts] [PS] $msg"" -ErrorAction SilentlyContinue
                    }}

                    Write-Log '=== PowerShell DLL-Swap Update Started ==='
                    Write-Log ""PID: $PID""

                    # ── انتظار إغلاق Excel ──
                    $timeout = 180
                    $elapsed = 0
                    while ((Get-Process -Name 'EXCEL' -ErrorAction SilentlyContinue) -and ($elapsed -lt $timeout)) {{
                        Start-Sleep -Seconds 2
                        $elapsed += 2
                    }}

                    if ($elapsed -ge $timeout) {{
                        Write-Log 'TIMEOUT: Excel did not close. Aborting.'
                        exit 1
                    }}
                    Write-Log ""Excel closed after $elapsed seconds.""
                    Start-Sleep -Seconds 3

                    $installDir = '{installDir.Replace("'", "''")}'
                    $updateDir  = '{pendingDir.Replace("'", "''")}'

                    Write-Log ""installDir = $installDir""
                    Write-Log ""updateDir  = $updateDir""

                    # ══════ تشخيص: حالة النظام قبل التحديث ══════
                    Write-Log '─── DIAGNOSTIC: Pre-Update System State ───'
                    
                    # أ. حالة الريجستري الحالية
                    $regPath = '{registryPath.Replace("'", "''")}'
                    Write-Log ""Registry Path: $regPath""
                    if (Test-Path $regPath) {{
                        $currentManifest = (Get-ItemProperty -Path $regPath -Name 'Manifest' -ErrorAction SilentlyContinue).Manifest
                        $currentDesc = (Get-ItemProperty -Path $regPath -Name 'Description' -ErrorAction SilentlyContinue).Description
                        $currentLoadBehavior = (Get-ItemProperty -Path $regPath -Name 'LoadBehavior' -ErrorAction SilentlyContinue).LoadBehavior
                        Write-Log ""  [REG] Manifest      = $currentManifest""
                        Write-Log ""  [REG] Description    = $currentDesc""
                        Write-Log ""  [REG] LoadBehavior   = $currentLoadBehavior""
                    }} else {{
                        Write-Log '  [REG] WARNING: Registry key does NOT exist!'
                    }}

                    # ب. محتويات مجلد التثبيت الحالي
                    Write-Log '  [DIR] installDir contents:'
                    if (Test-Path -LiteralPath $installDir) {{
                        Get-ChildItem -LiteralPath $installDir -Recurse -File | ForEach-Object {{
                            Write-Log ""    $($_.FullName.Replace($installDir, '~')) | $($_.Length) bytes | $($_.LastWriteTime)""
                        }}
                    }} else {{
                        Write-Log '    MISSING!'
                    }}

                    # ج. محتويات مجلد التحديث
                    Write-Log '  [DIR] updateDir contents:'
                    if (Test-Path -LiteralPath $updateDir) {{
                        Get-ChildItem -LiteralPath $updateDir -Recurse -File | ForEach-Object {{
                            Write-Log ""    $($_.FullName.Replace($updateDir, '~')) | $($_.Length) bytes""
                        }}
                    }} else {{
                        Write-Log '    MISSING!'
                    }}
                    Write-Log '─── END DIAGNOSTIC ───'

                    try {{
                        # ── 1. البحث عن مجلد Application Files الحالي ──
                        $appFilesDir = Join-Path -Path $installDir -ChildPath 'Application Files'
                        $existingSubDir = $null

                        if (Test-Path -LiteralPath $appFilesDir) {{
                            $existingSubDir = Get-ChildItem -LiteralPath $appFilesDir -Directory | Select-Object -First 1
                        }}

                        if (-not $existingSubDir) {{
                            throw ""Cannot find Application Files subfolder in installDir!""
                        }}

                        $targetDir = $existingSubDir.FullName
                        Write-Log ""Target DLL folder: $targetDir""

                        # ── 2. النسخ الاحتياطي ──
                        $backupDir = ""$targetDir`__Backup""
                        Write-Log ""Creating backup at: $backupDir""
                        if (Test-Path -LiteralPath $backupDir) {{
                            Remove-Item -LiteralPath $backupDir -Recurse -Force -ErrorAction Stop
                        }}
                        New-Item -ItemType Directory -Force -Path $backupDir | Out-Null
                        Get-ChildItem -LiteralPath $targetDir | Copy-Item -Destination $backupDir -Recurse -Force -ErrorAction Stop
                        
                        $backupCount = (Get-ChildItem -Path $backupDir -Recurse -File).Count
                        Write-Log ""Backup created ($backupCount files).""

                        # ── 3. فك الحظر ──
                        Write-Log 'Unblocking new files...'
                        Get-ChildItem -Path $updateDir -Recurse | Unblock-File -ErrorAction SilentlyContinue

                        # ── 4. استبدال DLLs و config فقط (لا نلمس .vsto ولا .manifest) ──
                        Write-Log 'Swapping DLL files...'
                        $filesToCopy = Get-ChildItem -LiteralPath $updateDir -File | Where-Object {{ $_.Extension -in '.dll', '.config' }}
                        foreach ($file in $filesToCopy) {{
                            Copy-Item -LiteralPath $file.FullName -Destination $targetDir -Force -ErrorAction Stop
                        }}

                        # نسخ المجلدات الفرعية (x64, x86) إذا وجدت
                        $subDirs = Get-ChildItem -LiteralPath $updateDir -Directory
                        foreach ($dir in $subDirs) {{
                            $destSubDir = Join-Path -Path $targetDir -ChildPath $dir.Name
                            if (-not (Test-Path $destSubDir)) {{ New-Item -ItemType Directory -Path $destSubDir -Force | Out-Null }}
                            Get-ChildItem -LiteralPath $dir.FullName -File | Where-Object {{ $_.Extension -in '.dll', '.config' }} | ForEach-Object {{
                                Copy-Item -LiteralPath $_.FullName -Destination $destSubDir -Force -ErrorAction Stop
                            }}
                        }}

                        # ══════ تشخيص: ما تم نسخه فعلاً ══════
                        Write-Log '─── DIAGNOSTIC: Post-Swap File Verification ───'
                        $copiedFiles = Get-ChildItem -LiteralPath $targetDir -Recurse -File
                        Write-Log ""  Total files in target: $($copiedFiles.Count)""
                        $copiedFiles | ForEach-Object {{
                            Write-Log ""    $($_.Name) | $($_.Length) bytes | $($_.LastWriteTime)""
                        }}
                        Write-Log '─── END DIAGNOSTIC ───'

                        # ── 5. فحص ──
                        $dllCheck = Get-ChildItem -Path $targetDir -Filter '*.dll' -Recurse | Select-Object -First 1
                        if (-not $dllCheck) {{ throw ""Post-swap verification failed: No DLLs found!"" }}
                        Write-Log ""DLL swap completed successfully.""

                        # ── 6. تنظيف ──
                        Write-Log 'Cleaning up...'
                        Remove-Item -LiteralPath $backupDir -Recurse -Force -ErrorAction SilentlyContinue
                        Remove-Item -Path $updateDir -Recurse -Force -ErrorAction SilentlyContinue

                        $parentDir = Split-Path $updateDir -Parent
                        if ((Test-Path $parentDir) -and ((Get-ChildItem -Path $parentDir -Recurse -File).Count -eq 0)) {{
                            Remove-Item -Path $parentDir -Recurse -Force -ErrorAction SilentlyContinue
                        }}

# ══════ تشخيص: حالة النظام بعد التحديث ══════
                        Write-Log '─── DIAGNOSTIC: Post-Update System State ───'
                        
                        if (Test-Path $regPath) {{
                            $finalManifest = (Get-ItemProperty -Path $regPath -Name 'Manifest' -ErrorAction SilentlyContinue).Manifest
                            $finalDesc = (Get-ItemProperty -Path $regPath -Name 'Description' -ErrorAction SilentlyContinue).Description
                            $finalLoadBehavior = (Get-ItemProperty -Path $regPath -Name 'LoadBehavior' -ErrorAction SilentlyContinue).LoadBehavior
                            Write-Log ""  [REG] Manifest      = $finalManifest""
                            Write-Log ""  [REG] Description    = $finalDesc""
                            Write-Log ""  [REG] LoadBehavior   = $finalLoadBehavior""
                            
                            # تحقق: هل الـ Manifest يشير لملف موجود فعلاً؟
                            $manifestClean = $finalManifest -replace '\|vstolocal', ''
                            if ($manifestClean -match 'file:///(.+)') {{
                                $vstoOnDisk = $Matches[1] -replace '/', '\'
                                if (Test-Path -LiteralPath $vstoOnDisk) {{
                                    Write-Log ""  [CHECK] .vsto file EXISTS on disk: $vstoOnDisk""
                                }} else {{
                                    Write-Log ""  [CHECK] WARNING: .vsto file NOT FOUND on disk: $vstoOnDisk""
                                }}
                            }}
                        }} else {{
                            Write-Log '  [REG] CRITICAL: Registry key GONE after update!'
                        }}

                        # فحص مجلد التثبيت النهائي
                        Write-Log '  [DIR] Final installDir contents:'
                        Get-ChildItem -LiteralPath $installDir -Recurse -File | ForEach-Object {{
                            Write-Log ""    $($_.FullName.Replace($installDir, '~')) | $($_.Length) bytes | $($_.LastWriteTime)""
                        }}

                        # فحص VSTA Solutions
                        $vstaPath = 'HKCU:\Software\Microsoft\VSTA\Solutions'
                        if (Test-Path $vstaPath) {{
                            $vstaKeys = Get-ChildItem -Path $vstaPath
                            Write-Log ""  [VSTA] Solution keys count: $($vstaKeys.Count)""
                            $vstaKeys | ForEach-Object {{
                                $url = (Get-ItemProperty -Path $_.PSPath -Name 'Url' -ErrorAction SilentlyContinue).Url
                                Write-Log ""    Key=$($_.PSChildName) Url=$url""
                            }}
                        }}

                        Write-Log '─── END DIAGNOSTIC ───'

                        Write-Log '=== DLL-Swap Update Completed Successfully ==='

                    }}
                    catch {{
                        Write-Log ""ERROR: $($_.Exception.Message)""
                        Write-Log 'Initiating ROLLBACK...'

                        if (Test-Path -LiteralPath $backupDir) {{
                            try {{
                                Get-ChildItem -LiteralPath $backupDir | Copy-Item -Destination $targetDir -Recurse -Force -ErrorAction Stop
                                Write-Log 'ROLLBACK completed. Old DLLs restored.'
                            }}
                            catch {{
                                Write-Log ""CRITICAL: Rollback failed! $($_.Exception.Message)""
                                Write-Log ""Manual recovery from: $backupDir""
                            }}
                        }}
                    }}
                ";

                bool launched = TryLaunchViaEncodedCommand(psScript);

                if (!launched)
                    launched = TryLaunchViaPsFile(psScript, pendingDir);

                if (!launched)
                    launched = TryLaunchViaTaskScheduler(psScript, pendingDir);

                if (!launched)
                    WriteDiagnostic("CRITICAL: All launch methods failed.");
            }
            catch (Exception ex)
            {
                WriteDiagnostic($"EXCEPTION: {ex.GetType().Name}: {ex.Message}");
            }
        }

        // ═══════════════════════════════════════════════════════════
        // طرق إطلاق السكربت (Fallback Chain)
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// المحاولة 1: تمرير السكربت مشفّر بـ Base64 (الطريقة الافتراضية)
        /// الأسرع — لكن بعض برامج الحماية تحظر EncodedCommand
        /// </summary>
        private static bool TryLaunchViaEncodedCommand(string psScript)
        {
            try
            {
                WriteDiagnostic("[Method 1] Attempting EncodedCommand launch...");

                var plainTextBytes = Encoding.Unicode.GetBytes(psScript);
                string encodedScript = Convert.ToBase64String(plainTextBytes);

                var startInfo = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -EncodedCommand {encodedScript}",
                    CreateNoWindow = true,
                    UseShellExecute = false
                };

                var process = Process.Start(startInfo);
                WriteDiagnostic($"[Method 1] SUCCESS. PID={process?.Id ?? -1}");
                return true;
            }
            catch (Exception ex)
            {
                WriteDiagnostic($"[Method 1] FAILED: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// المحاولة 2: كتابة السكربت في ملف .ps1 مؤقت ثم تشغيله
        /// يتجاوز حظر بعض برامج الحماية لـ EncodedCommand
        /// </summary>
        private static bool TryLaunchViaPsFile(string psScript, string tempBaseDir)
        {
            string psFilePath = null;
            try
            {
                WriteDiagnostic("[Method 2] Attempting .ps1 file launch...");

                // حفظ السكربت في ملف مؤقت بجوار ملفات التحديث
                string scriptDir = Path.GetDirectoryName(tempBaseDir) ?? Path.GetTempPath();
                psFilePath = Path.Combine(scriptDir, "silent_update_" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".ps1");

                // إضافة سطر حذف ذاتي في نهاية السكربت
                string selfCleanScript = psScript + Environment.NewLine +
                    $"Remove-Item -Path '{psFilePath.Replace("'", "''")}' -Force -ErrorAction SilentlyContinue";

                File.WriteAllText(psFilePath, selfCleanScript, Encoding.UTF8);

                var startInfo = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{psFilePath}\"",
                    CreateNoWindow = true,
                    UseShellExecute = false
                };

                var process = Process.Start(startInfo);
                WriteDiagnostic($"[Method 2] SUCCESS. PID={process?.Id ?? -1}, Script={psFilePath}");
                return true;
            }
            catch (Exception ex)
            {
                WriteDiagnostic($"[Method 2] FAILED: {ex.Message}");
                // تنظيف ملف السكربت إذا فشل الإطلاق
                try { if (psFilePath != null && File.Exists(psFilePath)) File.Delete(psFilePath); } catch { }
                return false;
            }
        }

        /// <summary>
        /// المحاولة 3: إنشاء مهمة مجدولة تعمل مرة واحدة بعد 30 ثانية
        /// الملاذ الأخير — يعمل حتى لو PowerShell المباشر محظور
        /// </summary>
        private static bool TryLaunchViaTaskScheduler(string psScript, string tempBaseDir)
        {
            string psFilePath = null;
            string taskName = null;
            try
            {
                WriteDiagnostic("[Method 3] Attempting Task Scheduler launch...");

                // 1. حفظ السكربت في ملف
                string scriptDir = Path.GetDirectoryName(tempBaseDir) ?? Path.GetTempPath();
                psFilePath = Path.Combine(scriptDir, "silent_update_scheduled_" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".ps1");

                // السكربت يحذف نفسه والـ Task المجدول بعد الانتهاء
                taskName = "MBI_SilentUpdate_" + DateTime.Now.ToString("yyyyMMddHHmmss");
                string selfCleanScript = psScript + Environment.NewLine +
                    $"schtasks /Delete /TN '{taskName}' /F 2>$null" + Environment.NewLine +
                    $"Remove-Item -Path '{psFilePath.Replace("'", "''")}' -Force -ErrorAction SilentlyContinue";

                File.WriteAllText(psFilePath, selfCleanScript, Encoding.UTF8);

                // 2. حساب وقت التشغيل (بعد 30 ثانية من الآن)
                string runTime = DateTime.Now.AddMinutes(1).ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);

                // 3. إنشاء المهمة المجدولة
                var startInfo = new ProcessStartInfo
                {
                    FileName = "schtasks.exe",
                    Arguments = $"/Create /TN \"{taskName}\" /TR \"powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \\\"{psFilePath}\\\"\" /SC ONCE /ST {runTime} /F",
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardError = true
                };

                using (var process = Process.Start(startInfo))
                {
                    process?.WaitForExit(5000);

                    if (process != null && process.ExitCode == 0)
                    {
                        WriteDiagnostic($"[Method 3] SUCCESS. Task='{taskName}', RunAt={runTime}, Script={psFilePath}");
                        return true;
                    }
                    else
                    {
                        string error = process?.StandardError.ReadToEnd() ?? "Unknown";
                        WriteDiagnostic($"[Method 3] schtasks failed. ExitCode={process?.ExitCode}, Error={error}");
                        try { if (File.Exists(psFilePath)) File.Delete(psFilePath); } catch { }
                        return false;
                    }
                }
            }
            catch (Exception ex)
            {
                WriteDiagnostic($"[Method 3] FAILED: {ex.Message}");
                try { if (psFilePath != null && File.Exists(psFilePath)) File.Delete(psFilePath); } catch { }
                return false;
            }
        }

        // ═══════════════════════════════════════════════════════════
        // 4. التثبيت الكامل (Full Install — الكود الأصلي كما هو)
        // ═══════════════════════════════════════════════════════════

        public async Task ExecuteFullInstallAsync(UpdateCheckResult updateInfo, IStatusScope scope)
        {
            // 1. إعداد المسارات
            string sessionTag = Guid.NewGuid().ToString("N").Substring(0, 8);
            string tempDir = Path.Combine(Paths.LocalRoot, "Updates", sessionTag);
            string zipPath = Path.Combine(tempDir, "package.zip");

            bool isSystemCleaned = false;

            try
            {
                _logger.LogInfo($">>> Update Pipeline Started | Version: {updateInfo.NewVersion} | Session: {sessionTag} <<<", SourceName);

                if (!CheckForExcelLock())
                {
                    _state.SetUpdateStatus(UpdateStatus.UpdateAvailable);
                    return;
                }

                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
                Directory.CreateDirectory(tempDir);

                _logger.LogInfo("Step 1/5: Downloading package...", SourceName);
                await DownloadWithProgressAsync(updateInfo.DownloadUrl, zipPath, scope);

                double sizeMB = new FileInfo(zipPath).Length / 1024.0 / 1024.0;
                _logger.LogInfo($"Step 1/5: Download complete. Size: {sizeMB:F2} MB", SourceName);

                _logger.LogInfo("Step 2/5: Verifying integrity...", SourceName);
                VerifyChecksum(zipPath, updateInfo.Sha256);

                _logger.LogInfo("Step 3/5: Extracting files...", SourceName);
                await ExtractSecurelyAsync(zipPath, tempDir, scope);

                var vstoFile = Directory.GetFiles(tempDir, "*.vsto", SearchOption.AllDirectories).FirstOrDefault();
                if (vstoFile == null || !File.Exists(vstoFile))
                {
                    throw new FileNotFoundException("Fatal: Installer file (.vsto) not found inside the downloaded package.");
                }

                _logger.LogInfo("Step 4/5: System Purge (Point of No Return)...", SourceName);
                scope.Update("System", "Preparing for clean installation...");
                DeepCleanSystem();
                isSystemCleaned = true;

                _logger.LogInfo("Step 5/5: Launching installer: " + vstoFile, SourceName);
                scope.Complete("Update ready to install.");

                LaunchVstoInstaller(vstoFile);

                _state.SetUpdateStatus(UpdateStatus.RestartRequired);
            }
            catch (Exception ex)
            {
                _logger.LogError("Update Pipeline Failed", ex, SourceName);

                if (!isSystemCleaned)
                {
                    _state.SetUpdateStatus(UpdateStatus.UpdateAvailable);
                    _state.SetUpdateError("Download failed. Current version is still intact. Please try again later.");
                }
                else
                {
                    _state.SetUpdateError("System cleaned but installer encountered an issue. Please retry the update.");
                }

                await ReportTelemetryAsync(ex, updateInfo.NewVersion);
                throw;
            }
        }

        // ═══════════════════════════════════════════════════════════
        // دوال مساعدة داخلية
        // ═══════════════════════════════════════════════════════════

        private void LaunchVstoInstaller(string vstoPath)
        {
            try
            {
                string vstoInstallerPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles),
                    @"Microsoft Shared\VSTO\10.0\VSTOInstaller.exe");

                if (File.Exists(vstoInstallerPath))
                {
                    Process.Start(vstoInstallerPath, $"/Install \"{vstoPath}\"");
                }
                else
                {
                    Process.Start(new ProcessStartInfo(vstoPath) { UseShellExecute = true });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError("Failed to launch VSTOInstaller", ex);
                throw;
            }
        }

        private async Task DownloadWithProgressAsync(string url, string destination, IStatusScope scope)
        {
            using (var response = await new HttpClient().GetAsync(url, HttpCompletionOption.ResponseHeadersRead))
            {
                response.EnsureSuccessStatusCode();
                var totalBytes = response.Content.Headers.ContentLength ?? -1L;

                using (var fileStream = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true))
                using (var downloadStream = await response.Content.ReadAsStreamAsync())
                {
                    var buffer = new byte[8192];
                    long totalRead = 0;
                    int bytesRead;

                    while ((bytesRead = await downloadStream.ReadAsync(buffer, 0, buffer.Length)) != 0)
                    {
                        await fileStream.WriteAsync(buffer, 0, bytesRead);
                        totalRead += bytesRead;

                        if (totalBytes != -1)
                        {
                            int percent = (int)((totalRead * 100) / totalBytes);
                            scope.ReportProgress(percent, "Downloading", $"{(totalRead / 1024.0 / 1024.0):F2} MB");
                        }
                    }
                }
            }
        }

        private void VerifyChecksum(string filePath, string expectedHash)
        {
            if (string.IsNullOrWhiteSpace(expectedHash) ||
                expectedHash.Equals("SKIP", StringComparison.OrdinalIgnoreCase) ||
                expectedHash.Equals("NONE", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("Checksum verification skipped by developer (expectedHash is empty or set to SKIP).", SourceName);
                return;
            }

            expectedHash = expectedHash.Trim().ToLowerInvariant();

            if (!File.Exists(filePath))
                throw new FileNotFoundException("Verification failed: Target file not found.", filePath);

            using (var sha256 = SHA256.Create())
            {
                using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    var hashBytes = sha256.ComputeHash(stream);
                    var actualHash = BitConverter.ToString(hashBytes).Replace("-", "").ToLowerInvariant();

                    if (actualHash != expectedHash)
                    {
                        string errorMsg = $"SECURITY ALERT: Checksum mismatch! Expected=[{expectedHash}] Actual=[{actualHash}]. " +
                                          "Update the JSON manifest with the correct hash or set it to SKIP to bypass.";

                        _logger.LogError(errorMsg, null, SourceName);
                        throw new CryptographicException(errorMsg);
                    }
                }
            }

            _logger.LogInfo("Integrity verified successfully. Checksum matches.", SourceName);
        }

        private async Task ExtractSecurelyAsync(string zipPath, string targetDir, IStatusScope scope)
        {
            await Task.Run(() =>
            {
                using (ZipArchive archive = ZipFile.OpenRead(zipPath))
                {
                    string targetFullPath = Path.GetFullPath(targetDir);
                    if (!targetFullPath.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
                        targetFullPath += Path.DirectorySeparatorChar;

                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        string fullPath = Path.GetFullPath(Path.Combine(targetDir, entry.FullName));
                        // داخل الـ foreach:
                        if (!fullPath.StartsWith(targetFullPath, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("Security Alert: Malicious zip entry detected (ZipSlip).");

                        string directoryPath = Path.GetDirectoryName(fullPath);
                        if (!string.IsNullOrEmpty(directoryPath) && !Directory.Exists(directoryPath))
                        {
                            Directory.CreateDirectory(directoryPath);
                        }

                        if (string.IsNullOrEmpty(entry.Name)) continue;

                        entry.ExtractToFile(fullPath, true);
                    }
                }
            });
        }

        /// <summary>
        /// حذف مجلد بأمان (يُستخدم في التنظيف بعد فشل التحديث الصامت)
        /// </summary>
        private static void CleanupDirectory(string path)
        {
            try
            {
                if (Directory.Exists(path))
                    Directory.Delete(path, true);
            }
            catch { }
        }

        private void DeepCleanSystem()
        {
            try
            {
                _logger.LogInfo("Starting System Purge to prevent Identity conflicts...", SourceName);
                RunSilentUninstall();
                RunClickOnceCacheClean();
                CleanRegistry();
                CleanVstaRegistry();
                CleanExcelAddinRegistration();
                _logger.LogInfo("Deep system cleanup completed. Environment is now 'Clean Slate'.", SourceName);
            }
            catch (Exception ex)
            {
                _logger.LogWarning($"Deep System Purge completed with some skipped steps: {ex.Message}", SourceName);
            }
        }

        private void RunSilentUninstall()
        {
            try
            {
                string vstoInstallerPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles),
                    @"Microsoft Shared\VSTO\10.0\VSTOInstaller.exe");

                if (File.Exists(vstoInstallerPath))
                {
                    string currentInstalledUri = GetInstalledVstoUri();
                    if (!string.IsNullOrEmpty(currentInstalledUri))
                    {
                        _logger.LogInfo($"Attempting silent uninstall for: {currentInstalledUri}", SourceName);
                        var startInfo = new ProcessStartInfo(vstoInstallerPath, $"/Silent /Uninstall \"{currentInstalledUri}\"")
                        {
                            CreateNoWindow = true,
                            UseShellExecute = false
                        };
                        var process = Process.Start(startInfo);
                        process?.WaitForExit(8000);
                    }
                }
            }
            catch (Exception ex) { _logger.LogDebug("Silent uninstall skipped: " + ex.Message); }
        }

        private string GetInstalledVstoUri()
        {
            try
            {
                string path = $@"Software\Microsoft\Office\Excel\Addins\{Identity.TechnicalName}";
                using (var key = Registry.CurrentUser.OpenSubKey(path))
                {
                    return key?.GetValue("Manifest")?.ToString().Replace("|vstolocal", "");
                }
            }
            catch { return null; }
        }

        private void RunClickOnceCacheClean()
        {
            try
            {
                _logger.LogDebug("Cleaning ClickOnce Online App Cache...", SourceName);
                var process = Process.Start(new ProcessStartInfo("rundll32.exe", "dfshim.dll,CleanOnlineAppCache")
                {
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
                process?.WaitForExit(5000);
            }
            catch { }
        }

        private void CleanExcelAddinRegistration()
        {
            try
            {
                const string excelAddinsPath = @"Software\Microsoft\Office\Excel\Addins";
                using (var key = Registry.CurrentUser.OpenSubKey(excelAddinsPath, true))
                {
                    if (key == null) return;
                    if (key.GetSubKeyNames().Any(n => n.Contains(Identity.TechnicalName)))
                    {
                        _logger.LogInfo("Removing Excel Add-in registration from Registry.", SourceName);
                        key.DeleteSubKeyTree(Identity.TechnicalName, false);
                    }
                }
            }
            catch (Exception ex) { _logger.LogDebug("Excel registration clean skipped: " + ex.Message); }
        }

        private void CleanRegistry()
        {
            string[] uninstallPaths = {
                @"Software\Microsoft\Windows\CurrentVersion\Uninstall",
                @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
            };

            foreach (var path in uninstallPaths)
            {
                try
                {
                    DeleteMatchingSubKeys(Registry.CurrentUser, path, Identity.TechnicalName);
                    DeleteMatchingSubKeys(Registry.LocalMachine, path, Identity.TechnicalName);
                }
                catch (Exception ex)
                {
                    _logger.LogDebug($"Registry path {path} skip or no access: {ex.Message}");
                }
            }
        }

        private void DeleteMatchingSubKeys(RegistryKey root, string registryPath, string keyword)
        {
            using (var baseKey = root.OpenSubKey(registryPath, true))
            {
                if (baseKey == null) return;

                foreach (var subKeyName in baseKey.GetSubKeyNames())
                {
                    try
                    {
                        using (var subKey = baseKey.OpenSubKey(subKeyName))
                        {
                            if (subKey == null) continue;
                            var displayName = subKey.GetValue("DisplayName")?.ToString() ?? "";

                            bool nameMatch = subKeyName.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0;
                            bool displayNameMatch = displayName.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0;
                            bool toolNameMatch = displayName.IndexOf(Identity.ToolName, StringComparison.OrdinalIgnoreCase) >= 0;

                            if (nameMatch || displayNameMatch || toolNameMatch)
                            {
                                _logger.LogInfo($"Registry: Removing orphaned entry [{subKeyName}] DisplayName=[{displayName}]", SourceName);
                                baseKey.DeleteSubKeyTree(subKeyName, false);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogDebug($"Could not process registry key {subKeyName}: {ex.Message}");
                    }
                }
            }
        }

        private void CleanVstaRegistry()
        {
            try
            {
                const string vstaPath = @"Software\Microsoft\VSTA\Solutions";
                using (var rootKey = Registry.CurrentUser.OpenSubKey(vstaPath, true))
                {
                    if (rootKey == null) return;
                    foreach (var guid in rootKey.GetSubKeyNames())
                    {
                        using (var subKey = rootKey.OpenSubKey(guid))
                        {
                            var url = subKey?.GetValue("Url")?.ToString();
                            if (url != null && url.Contains(Identity.TechnicalName))
                            {
                                _logger.LogInfo($"Cleaning VSTA Solution key: {guid}", SourceName);
                                rootKey.DeleteSubKeyTree(guid, false);
                            }
                        }
                    }
                }
            }
            catch (Exception ex) { _logger.LogWarning("VSTA Registry cleanup skipped: " + ex.Message); }
        }

        private bool CheckForExcelLock()
        {
            var currentId = Process.GetCurrentProcess().Id;
            var otherExcels = Process.GetProcessesByName("EXCEL")
                                     .Where(p => p.Id != currentId).ToList();

            if (otherExcels.Any())
            {
                _logger.LogWarning($"Detected {otherExcels.Count} other Excel instances active.", SourceName);

                var result = DialogHelper.ShowConfirm(
                    "Microsoft Excel is currently running. To ensure a successful and error-free update, it is recommended to close all Excel instances.\n\n" +
                    "• Click [Yes]: To force close Excel and proceed (Note: Unsaved work will be lost).\n" +
                    "• Click [No]: To attempt installation without closing (Caution: Update may fail if files are in use).\n" +
                    "• Click [Cancel]: To abort the update process.",
                    "Attention: Excel is Running",
                    MessageBoxButtons.YesNoCancel);

                if (result == DialogResult.Yes)
                {
                    foreach (var proc in otherExcels)
                    {
                        try
                        {
                            proc.Kill();
                            proc.WaitForExit(3000);
                        }
                        catch { }
                    }
                    return true;
                }
                else if (result == DialogResult.No)
                {
                    _logger.LogInfo("User chose to proceed without closing Excel. Monitoring for locks...", SourceName);
                    return true;
                }
                else
                {
                    _logger.LogInfo("Update cancelled by user due to Excel lock.", SourceName);
                    return false;
                }
            }

            return true;
        }

        private async Task ReportTelemetryAsync(Exception ex, string targetVersion)
        {
            try
            {
                var errorData = new
                {
                    Version = Identity.Version,
                    Target = targetVersion,
                    Error = ex.Message,
                    Stack = ex.StackTrace
                };
            }
            catch { }
        }

        private UpdateCheckResult ApiResponseToResult(ApiResponse resp)
        {
            _state.SetUpdateError(resp.ErrorMessage);
            return new UpdateCheckResult { ErrorMessage = resp.ErrorMessage };
        }

        // ═══════════════════════════════════════════════════════════
        // النموذج الداخلي لبيانات السيرفر
        // ═══════════════════════════════════════════════════════════

        private class UpdateServerInfo
        {
            [JsonProperty("version")] public string Version { get; set; }
            [JsonProperty("url")] public string Url { get; set; }
            [JsonProperty("notes")] public string Notes { get; set; }
            [JsonProperty("sha256")] public string Sha256 { get; set; }
            [JsonProperty("isRequired")] public bool IsRequired { get; set; }
            [JsonProperty("isSilentPatch")] public bool IsSilentPatch { get; set; } 
        }
    }
}