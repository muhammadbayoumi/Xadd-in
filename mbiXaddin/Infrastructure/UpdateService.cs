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
        private static readonly object _silentLock = new object();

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
                File.AppendAllText(_silentLogPath, line);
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
        private string ResolveCurrentInstallDir()
        {
            try
            {
                // الطريقة الأساسية: موقع الـ DLL الحالي
                string assemblyLocation = System.Reflection.Assembly.GetExecutingAssembly().Location;
                if (!string.IsNullOrEmpty(assemblyLocation))
                {
                    string dir = Path.GetDirectoryName(assemblyLocation);
                    if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                    {
                        _logger.LogDebug($"[SilentPatch] Install dir resolved from Assembly: {dir}", SourceName);
                        return dir;
                    }
                }

                // الطريقة البديلة: من الـ Registry (Manifest path)
                string registryPath = $@"Software\Microsoft\Office\Excel\Addins\{Identity.TechnicalName}";
                using (var key = Registry.CurrentUser.OpenSubKey(registryPath))
                {
                    var manifest = key?.GetValue("Manifest")?.ToString();
                    if (!string.IsNullOrEmpty(manifest))
                    {
                        // المسار يكون بشكل: file:///C:/path/to/addin.vsto|vstolocal
                        manifest = manifest.Replace("|vstolocal", "");
                        if (manifest.StartsWith("file:///"))
                            manifest = new Uri(manifest).LocalPath;

                        string dir = Path.GetDirectoryName(manifest);
                        if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                        {
                            _logger.LogDebug($"[SilentPatch] Install dir resolved from Registry: {dir}", SourceName);
                            return dir;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning($"[SilentPatch] Failed to resolve install dir: {ex.Message}", SourceName);
            }

            return null;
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

            // ─── تشخيص مبكر: سجّل حتى لو كانت القيم فارغة ───
            WriteDiagnostic("=== ExecuteSilentUpdateOnExitIfPending CALLED ===");
            WriteDiagnostic($"  pendingDir = '{pendingDir ?? "NULL"}'");
            WriteDiagnostic($"  installDir = '{installDir ?? "NULL"}'");

            // لا يوجد تحديث مُعلّق
            if (string.IsNullOrEmpty(pendingDir) || string.IsNullOrEmpty(installDir))
            {
                WriteDiagnostic("EXIT: No pending update (variables are null/empty).");
                return;
            }

            // تأكد أن المجلدات لا تزال موجودة
            bool pendingExists = Directory.Exists(pendingDir);
            bool installExists = Directory.Exists(installDir);
            WriteDiagnostic($"  pendingDir exists = {pendingExists}");
            WriteDiagnostic($"  installDir exists = {installExists}");

            if (!pendingExists || !installExists)
            {
                WriteDiagnostic("EXIT: One or both directories no longer exist.");
                return;
            }

            try
            {
                // ══════════════════════════════════════════════════
                // سكربت PowerShell يكتب في نفس ملف الـ Log الثابت
                // ══════════════════════════════════════════════════
                string logFile = _silentLogPath;

                string psScript = $@"
                    $logFile = '{logFile.Replace("'", "''")}'
                    
                    function Write-Log($msg) {{
                        $ts = Get-Date -Format 'yyyy-MM-dd HH:mm:ss'
                        Add-Content -Path $logFile -Value ""[$ts] [PS] $msg"" -ErrorAction SilentlyContinue
                    }}

                    Write-Log '=== PowerShell Silent Update Script Started ==='
                    Write-Log ""PID: $PID""

                    # ── الخطوة 0: انتظار إغلاق Excel (حد أقصى 3 دقائق) ──
                    $timeout = 180
                    $elapsed = 0
                    while ((Get-Process -Name 'EXCEL' -ErrorAction SilentlyContinue) -and ($elapsed -lt $timeout)) {{
                        Start-Sleep -Seconds 2
                        $elapsed += 2
                    }}

                    if ($elapsed -ge $timeout) {{
                        Write-Log 'TIMEOUT: Excel did not close within 3 minutes. Aborting update.'
                        exit 1
                    }}
                    
                    Write-Log ""Excel closed after $elapsed seconds. Proceeding...""
                    
                    # ── انتظار إضافي لتحرير الملفات (مهم جداً) ──
                    Start-Sleep -Seconds 3

                    $installDir = '{installDir.Replace("'", "''")}'
                    $updateDir  = '{pendingDir.Replace("'", "''")}'
                    $backupDir  = '{installDir.Replace("'", "''")}__Backup'

                    Write-Log ""installDir = $installDir""
                    Write-Log ""updateDir  = $updateDir""
                    Write-Log ""backupDir  = $backupDir""

                    try {{
                        # ── الخطوة 1: إنشاء النسخة الاحتياطية ──
                        Write-Log ""Creating backup at: $backupDir""
                        
                        if (Test-Path $backupDir) {{ 
                            Remove-Item -Path $backupDir -Recurse -Force -ErrorAction Stop 
                        }}
                        
                        New-Item -ItemType Directory -Force -Path $backupDir | Out-Null
                        Copy-Item -Path ""$installDir\*"" -Destination $backupDir -Recurse -Force -ErrorAction Stop

                        # فحص: هل النسخ الاحتياطي نجح فعلاً؟
                        $backupCount = (Get-ChildItem -Path $backupDir -Recurse -File).Count
                        if ($backupCount -eq 0) {{
                            throw ""Backup verification failed: backup directory is empty!""
                        }}
                        Write-Log ""Backup created successfully ($backupCount files).""

                        # ── الخطوة 2: تطبيق التحديث (Overwrite) ──
                        Write-Log 'Applying update files...'
                        Copy-Item -Path ""$updateDir\*"" -Destination $installDir -Recurse -Force -ErrorAction Stop

                        # فحص بسيط: تأكد أن DLL رئيسي موجود بعد النسخ
                        $dllCheck = Get-ChildItem -Path $installDir -Filter '*.dll' -Recurse | Select-Object -First 1
                        if (-not $dllCheck) {{
                            throw ""Post-update verification failed: No DLL files found after copy!""
                        }}
                        Write-Log ""Update applied successfully.""

                        # ── الخطوة 3: تنظيف بعد النجاح ──
                        Write-Log 'Cleaning up backup and temp files...'
                        Remove-Item -Path $backupDir -Recurse -Force -ErrorAction SilentlyContinue
                        Remove-Item -Path $updateDir -Recurse -Force -ErrorAction SilentlyContinue
                        
                        # حذف مجلد Updates الأب إذا أصبح فارغاً
                        $parentDir = Split-Path $updateDir -Parent
                        if ((Test-Path $parentDir) -and ((Get-ChildItem -Path $parentDir -Recurse -File).Count -eq 0)) {{
                            Remove-Item -Path $parentDir -Recurse -Force -ErrorAction SilentlyContinue
                        }}

                        Write-Log '=== Silent Update Completed Successfully ==='
                    }}
                    catch {{
                        Write-Log ""ERROR: $($_.Exception.Message)""
                        Write-Log 'Initiating ROLLBACK...'
                        
                        # ── خطة الطوارئ: استعادة النسخة القديمة ──
                        if (Test-Path $backupDir) {{
                            try {{
                                Copy-Item -Path ""$backupDir\*"" -Destination $installDir -Recurse -Force -ErrorAction Stop
                                Write-Log 'ROLLBACK completed successfully. Old version restored.'
                            }}
                            catch {{
                                Write-Log ""CRITICAL: Rollback also failed! $($_.Exception.Message)""
                                Write-Log ""Manual recovery needed from: $backupDir""
                            }}
                        }}
                        else {{
                            Write-Log 'WARNING: No backup directory found for rollback!'
                        }}
                        
                        # تنظيف مجلد التحديث (حتى لو فشل)
                        Remove-Item -Path $updateDir -Recurse -Force -ErrorAction SilentlyContinue
                    }}
                ";

                var plainTextBytes = Encoding.Unicode.GetBytes(psScript);
                string encodedScript = Convert.ToBase64String(plainTextBytes);

                var startInfo = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -EncodedCommand {encodedScript}",
                    CreateNoWindow = true,
                    UseShellExecute = false
                };

                WriteDiagnostic("Launching PowerShell process...");
                var process = Process.Start(startInfo);
                WriteDiagnostic($"PowerShell launched. PID={process?.Id ?? -1}");
            }
            catch (Exception ex)
            {
                WriteDiagnostic($"EXCEPTION launching PowerShell: {ex.GetType().Name}: {ex.Message}");
                // صمت تام — لا نريد أن نعيق إغلاق Excel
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
                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        string fullPath = Path.GetFullPath(Path.Combine(targetDir, entry.FullName));

                        if (!fullPath.StartsWith(Path.GetFullPath(targetDir), StringComparison.OrdinalIgnoreCase))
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
            [JsonProperty("isSilentPatch")] public bool IsSilentPatch { get; set; }  // ─── جديد ───
        }
    }
}