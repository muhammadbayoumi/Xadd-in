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
using Microsoft.Win32;
using Newtonsoft.Json;
using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.UI;

namespace mbiXaddin.Infrastructure.Update
{
    public class UpdateCheckResult
    {
        public bool IsUpdateAvailable { get; set; }
        public string NewVersion { get; set; }
        public string DownloadUrl { get; set; }
        public string ReleaseNotes { get; set; }
        public string Sha256 { get; set; }
        public bool IsRequired { get; set; }
        public string ErrorMessage { get; set; }
    }

    public interface IUpdateService
    {
        Task<UpdateCheckResult> CheckForUpdatesAsync();
        Task ExecuteFullInstallAsync(UpdateCheckResult updateInfo, IStatusScope scope);
    }

    public sealed class UpdateService : IUpdateService
    {
        private const string SourceName = "UpdateService";
        private readonly IHttpClientService _http;
        private readonly ILoggerService _logger;
        private readonly IAddinState _state;

        public UpdateService(IHttpClientService http, ILoggerService logger, IAddinState state)
        {
            _http = http;
            _logger = logger;
            _state = state;
        }

        public async Task<UpdateCheckResult> CheckForUpdatesAsync()
        {
            try
            {
                _logger.LogInfo("Initiating update check sequence...", SourceName);

                // ملاحظة: الحالة يتم تعيينها إلى Checking من خلال الـ Command قبل استدعاء هذه الدالة

                // 1. طلب البيانات من السيرفر
                var response = await _http.GetAsync(Endpoints.VersionCheckUri.ToString());

                if (!response.Success)
                {
                    _logger.LogWarning($"Update server unreachable: {response.ErrorMessage}", SourceName);
                    // إعادة الحالة إلى Idle لتمكين الزر مرة أخرى
                    _state.SetUpdateStatus(UpdateStatus.Idle);
                    return ApiResponseToResult(response);
                }

                // 2. تحليل البيانات (JSON Parsing)
                var serverInfo = JsonConvert.DeserializeObject<UpdateServerInfo>(response.Data);
                if (serverInfo == null || string.IsNullOrEmpty(serverInfo.Version))
                {
                    throw new Exception("Server returned invalid or empty version metadata.");
                }

                // 3. مقارنة الإصدارات
                Version.TryParse(Identity.Version, out var vLocal);
                Version.TryParse(serverInfo.Version, out var vServer);

                bool isAvailable = vServer > vLocal;

                if (isAvailable)
                {
                    // حالة وجود تحديث: تحديث الحالة ببيانات النسخة الجديدة
                    _state.SetUpdateResult(
                        serverInfo.Version,
                        serverInfo.Url,
                        serverInfo.Notes,
                        serverInfo.IsRequired,
                        serverInfo.Sha256
                    );

                    _logger.LogInfo($"Update found: Local v{vLocal} -> Server v{vServer}", SourceName);
                }
                else
                {
                    // حالة النظام محدث: إعادة الحالة إلى Idle فوراً ليفك قفل الزر (Enable Button)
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
                    IsRequired = serverInfo.IsRequired
                };
            }
            catch (Exception ex)
            {
                _logger.LogError("Update check pipeline failed exceptionally", ex, SourceName);

                // تأمين الواجهة: إعادة الحالة إلى Idle حتى في حالة الانهيار لضمان عدم بقاء الزر Disable
                _state.SetUpdateStatus(UpdateStatus.Idle);
                _state.SetUpdateError(ex.Message);

                return new UpdateCheckResult
                {
                    IsUpdateAvailable = false,
                    ErrorMessage = ex.Message
                };
            }
        }

        public async Task ExecuteFullInstallAsync(UpdateCheckResult updateInfo, IStatusScope scope)
        {
            // 1. إعداد المسارات
            string sessionTag = Guid.NewGuid().ToString("N").Substring(0, 8);
            string tempDir = Path.Combine(Paths.LocalRoot, "Updates", sessionTag);
            string zipPath = Path.Combine(tempDir, "package.zip");

            // متغير لتتبع هل قمنا بتنظيف النظام أم لا (للمساعدة في قرار الاستعادة)
            bool isSystemCleaned = false;

            try
            {
                _logger.LogInfo($">>> Update Pipeline Started | Version: {updateInfo.NewVersion} | Session: {sessionTag} <<<", SourceName);
                // الخطوة 1: فحص إكسيل (إذا ألغى المستخدم، نخرج قبل فعل أي شيء)
                if (!CheckForExcelLock())
                {
                    _state.SetUpdateStatus(UpdateStatus.UpdateAvailable);
                    return;
                }

                // الخطوة 2: إنشاء المجلد المؤقت
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
                Directory.CreateDirectory(tempDir);

                // الخطوة 3: التحميل (Download)
                // إذا فشل هنا، النسخة القديمة ما زالت تعمل تماماً ولم يتغير شيء
                _logger.LogInfo("Step 1/5: Downloading package...", SourceName);
                await DownloadWithProgressAsync(updateInfo.DownloadUrl, zipPath, scope);

                double sizeMB = new FileInfo(zipPath).Length / 1024.0 / 1024.0;
                _logger.LogInfo($"Step 1/5: Download complete. Size: {sizeMB:F2} MB", SourceName);

                // الخطوة 4: فحص الهاش (النسخة المحسنة التي تقبل SKIP)
                _logger.LogInfo("Step 2/5: Verifying integrity...", SourceName);
                VerifyChecksum(zipPath, updateInfo.Sha256);

                // الخطوة 5: فك الضغط (Extraction)
                _logger.LogInfo("Step 3/5: Extracting files...", SourceName);
                await ExtractSecurelyAsync(zipPath, tempDir, scope);

                // الخطوة 6: التحقق من وجود ملف الـ VSTO قبل الهدم
                // (أهم خطوة للأمان: نأكد أن الملف موجود فعلاً في المجلد المؤقت)
                var vstoFile = Directory.GetFiles(tempDir, "*.vsto", SearchOption.AllDirectories).FirstOrDefault();
                if (vstoFile == null || !File.Exists(vstoFile))
                {
                    throw new FileNotFoundException("Fatal: Installer file (.vsto) not found inside the downloaded package.");
                }

                // الخطوة 7: "نقطة العودة" - التنظيف العميق (Deep Clean)
                // الآن فقط نقوم بمسح السجل والكاش لأننا نملك البديل الجاهز
                _logger.LogInfo("Step 4/5: System Purge (Point of No Return)...", SourceName);
                scope.Update("System", "Preparing for clean installation...");
                DeepCleanSystem();
                isSystemCleaned = true; // علامة أننا قمنا بتعديل السجل

                // الخطوة 8: إطلاق التثبيت
                _logger.LogInfo("Step 5/5: Launching installer: " + vstoFile, SourceName);
                scope.Complete("Update ready to install.");

                // استخدام VSTOInstaller الرسمي لضمان أفضل توافق
                LaunchVstoInstaller(vstoFile);

                _state.SetUpdateStatus(UpdateStatus.RestartRequired);
            }
            catch (Exception ex)
            {
                _logger.LogError("Update Pipeline Failed", ex, SourceName);

                // منطق الاستعادة والحفاظ على النسخة السابقة:
                if (!isSystemCleaned)
                {
                    // الفشل حدث قبل مسح السجل (أثناء التحميل أو الهاش)
                    // النسخة القديمة لا تزال سليمة تماماً.
                    _state.SetUpdateStatus(UpdateStatus.UpdateAvailable);
                    _state.SetUpdateError("Download failed. Current version is still intact. Please try again later.");
                }
                else
                {
                    // الفشل حدث بعد مسح السجل (حالة نادرة جداً)
                    // هنا النظام "نظيف" ولكن المثبت لم يعمل.
                    _state.SetUpdateError("System cleaned but installer encountered an issue. Please retry the update.");
                }

                await ReportTelemetryAsync(ex, updateInfo.NewVersion);
                throw;
            }
        }

        private void LaunchVstoInstaller(string vstoPath)
        {
            try
            {
                string vstoInstallerPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles),
                    @"Microsoft Shared\VSTO\10.0\VSTOInstaller.exe");

                if (File.Exists(vstoInstallerPath))
                {
                    // تشغيل المثبت بشكل مستقل
                    Process.Start(vstoInstallerPath, $"/Install \"{vstoPath}\"");
                }
                else
                {
                    // Fallback: تشغيل الملف بالبرنامج الافتراضي إذا لم نجد المسار الرسمي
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
            // نستخدم الـ HttpClient الخاص بـ Infrastructure لضمان وجود الـ Proxy
            using (var response = await new HttpClient().GetAsync(url, HttpCompletionOption.ResponseHeadersRead))
            //using (var response = await _http.GetRawAsync(url, HttpCompletionOption.ResponseHeadersRead))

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
            // 1. التعامل مع "تجاهل الفحص" (Developer Escape Hatch)
            // إذا كان الهاش فارغاً أو كتب المطور كلمة "SKIP" أو "NONE" في ملف الـ JSON
            if (string.IsNullOrWhiteSpace(expectedHash) ||
                expectedHash.Equals("SKIP", StringComparison.OrdinalIgnoreCase) ||
                expectedHash.Equals("NONE", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogWarning("Checksum verification skipped by developer (expectedHash is empty or set to SKIP).", SourceName);
                return;
            }

            // 2. تنظيف الهاش المتوقع من أي مسافات زائدة (Human Error Protection)
            expectedHash = expectedHash.Trim().ToLowerInvariant();

            if (!File.Exists(filePath))
                throw new FileNotFoundException("Verification failed: Target file not found.", filePath);

            using (var sha256 = SHA256.Create())
            {
                // استخدام FileShare.Read لضمان عدم حدوث تعارض إذا كان ملف الـ Zip مفتوحاً للقراءة
                using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    var hashBytes = sha256.ComputeHash(stream);

                    // تحويل مصفوفة البايتات إلى نص (Lower Case وبدون فواصل)
                    var actualHash = BitConverter.ToString(hashBytes).Replace("-", "").ToLowerInvariant();

                    // 3. المقارنة الذكية والتبليغ التفصيلي
                    if (actualHash != expectedHash)
                    {
                        // رسالة خطأ احترافية تخبر المطور بالهاش الصحيح ليقوم بنسخه في ملف الـ JSON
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
                        // 1. حساب المسار الكامل للملف المستهدف
                        string fullPath = Path.GetFullPath(Path.Combine(targetDir, entry.FullName));

                        // 2. الحماية من Zip Slip (التأكد من أن الملف داخل المجلد المؤقت)
                        if (!fullPath.StartsWith(Path.GetFullPath(targetDir), StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("Security Alert: Malicious zip entry detected (ZipSlip).");

                        // 3. الحل: التأكد من إنشاء المجلد الذي سيحتوي على الملف (مهم جداً للـ SQLite والملفات المتداخلة)
                        string directoryPath = Path.GetDirectoryName(fullPath);
                        if (!string.IsNullOrEmpty(directoryPath) && !Directory.Exists(directoryPath))
                        {
                            Directory.CreateDirectory(directoryPath);
                        }

                        // 4. إذا كان الإدخال مجلداً فارغاً، نتخطاه لأننا أنشأناه بالفعل في الخطوة السابقة
                        if (string.IsNullOrEmpty(entry.Name)) continue;

                        // 5. استخراج الملف مع السماح باستبدال الملفات الموجودة
                        entry.ExtractToFile(fullPath, true);
                    }
                }
            });
        }

        private void DeepCleanSystem()
        {
            try
            {
                _logger.LogInfo("Starting System Purge to prevent Identity conflicts...", SourceName);

                // 1. المحاولة الرسمية: استخدام VSTOInstaller لعمل Uninstall صامت
                // هذا يحل مشكلة "Same identity" جذرياً لأنه يخبر ويندوز رسمياً بحذف الهوية
                RunSilentUninstall();

                // 2. تنظيف كاش ClickOnce (الأمر الشهير)
                RunClickOnceCacheClean();

                // 3. تنظيف السجل (Registry) لمسار الـ Uninstall التقليدي
                CleanRegistry();

                // 4. تنظيف مسار VSTA Solutions (المسؤول الأول عن رسالة Already Installed)
                CleanVstaRegistry();

                // 5. تنظيف مسار تسجيل الإضافة داخل Excel (لمنع تكرار الأيقونات في الـ Ribbon)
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
                    // سنحاول البحث عن الرابط المسجل حالياً في السجل (Registry) لحذفه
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

        // دالة مساعدة للحصول على الرابط المسجل للإضافة حالياً من ويندوز
        private string GetInstalledVstoUri()
        {
            try
            {
                // مسار تسجيل إضافات إكسيل
                string path = $@"Software\Microsoft\Office\Excel\Addins\{Identity.TechnicalName}";
                using (var key = Registry.CurrentUser.OpenSubKey(path))
                {
                    // القيمة "Manifest" هي التي تحتوي على رابط الـ .vsto الذي تم التثبيت منه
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
            catch { /* Ignore cache clean errors */ }
        }

        private void CleanExcelAddinRegistration()
        {
            try
            {
                // مسار تسجيل إضافات إكسيل في السجل
                const string excelAddinsPath = @"Software\Microsoft\Office\Excel\Addins";
                using (var key = Registry.CurrentUser.OpenSubKey(excelAddinsPath, true))
                {
                    if (key == null) return;
                    // إذا وجدنا مفتاح يحمل اسم الإضافة، نمسحه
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
            // المسارات التي يخزن فيها ويندوز معلومات "إلغاء التثبيت"
            string[] uninstallPaths = {
        @"Software\Microsoft\Windows\CurrentVersion\Uninstall",
        @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" // لمستخدمي 64-بت
    };

            foreach (var path in uninstallPaths)
            {
                try
                {
                    // نبحث في CurrentUser (أغلب إضافات VSTO تكون هنا)
                    DeleteMatchingSubKeys(Registry.CurrentUser, path, Identity.TechnicalName);

                    // نبحث في LocalMachine (لإصابات التثبيت التي تمت بصلاحيات مسؤول)
                    // ملاحظة: قد تفشل هذه إذا لم يكن المستخدم مسؤولاً، لذا نستخدم Try-Catch داخلي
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

                            // الحل المتوافق مع .NET Framework:
                            // نستخدم IndexOf مع StringComparison.OrdinalIgnoreCase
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

        /// <summary>
        /// هذا المسار هو المسؤول الحقيقي عن ظهور رسالة "Already Installed" في إضافات Office
        /// </summary>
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
                            // نبحث عن أي مفتاح يحتوي على اسم الإضافة في مساره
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

                // رسالة تخيير للمستخدم
                // IWin32Window يجبر الـ MessageBox على الظهور فوق نافذة Excel
                var excelHwnd = System.Diagnostics.Process.GetCurrentProcess().MainWindowHandle;
                var owner = new WindowWrapper(excelHwnd);

                var result = System.Windows.Forms.MessageBox.Show(
                    owner,
                    "Microsoft Excel is currently running. To ensure a successful and error-free update, it is recommended to close all Excel instances.\n\n" +
                    "• Click [Yes]: To force close Excel and proceed (Note: Unsaved work will be lost).\n" +
                    "• Click [No]: To attempt installation without closing (Caution: Update may fail if files are in use).\n" +
                    "• Click [Cancel]: To abort the update process.",
                    "Attention: Excel is Running",
                    System.Windows.Forms.MessageBoxButtons.YesNoCancel,
                    System.Windows.Forms.MessageBoxIcon.Warning);

                if (result == System.Windows.Forms.DialogResult.Yes)
                {
                    // خيار الإغلاق الإجباري
                    foreach (var proc in otherExcels)
                    {
                        try
                        {
                            proc.Kill();
                            proc.WaitForExit(3000); // ننتظر قليلاً لضمان تحرر الملفات
                        }
                        catch { /* تجاهل الأخطاء إذا كانت العملية أغلقت بالفعل */ }
                    }
                    return true;
                }
                else if (result == System.Windows.Forms.DialogResult.No)
                {
                    // المستخدم يريد التجربة رغم التحذير
                    _logger.LogInfo("User chose to proceed without closing Excel. Monitoring for locks...", SourceName);
                    return true;
                }
                else
                {
                    // المستخدم قرر إلغاء التحديث
                    _logger.LogInfo("Update cancelled by user due to Excel lock.", SourceName);
                    return false;
                }
            }

            return true; // لا يوجد إكسيل آخر، الطريق مفتوح
        }
        /// <summary>
        /// Wrapper بسيط لتمرير HWND كـ IWin32Window
        /// يضمن ظهور MessageBox فوق نافذة Excel دائماً
        /// </summary>
        internal sealed class WindowWrapper : System.Windows.Forms.IWin32Window
        {
            public WindowWrapper(IntPtr handle) { Handle = handle; }
            public IntPtr Handle { get; }
        }
        private async Task ReportTelemetryAsync(Exception ex, string targetVersion)
        {
            // كود افتراضي لإرسال الخطأ للسيرفر (Telemetry)
            try
            {
                var errorData = new
                {
                    Version = Identity.Version,
                    Target = targetVersion,
                    Error = ex.Message,
                    Stack = ex.StackTrace
                };
                // await _http.PostAsync(Endpoints.TelemetryUri, JsonConvert.SerializeObject(errorData));
            }
            catch { /* Ignore telemetry failure */ }
        }

        private UpdateCheckResult ApiResponseToResult(ApiResponse resp)
        {
            _state.SetUpdateError(resp.ErrorMessage);
            return new UpdateCheckResult { ErrorMessage = resp.ErrorMessage };
        }


        private class UpdateServerInfo
        {
            [JsonProperty("version")] public string Version { get; set; }
            [JsonProperty("url")] public string Url { get; set; }
            [JsonProperty("notes")] public string Notes { get; set; }
            [JsonProperty("sha256")] public string Sha256 { get; set; } // جديد
            [JsonProperty("isRequired")] public bool IsRequired { get; set; } // جديد
        }
    }
}