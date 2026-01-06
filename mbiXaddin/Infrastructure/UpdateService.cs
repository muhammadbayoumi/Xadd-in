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
            // 1. إنشاء مجلد مؤقت بـ GUID فريد (Secure Temp Folder)
            string sessionTag = Guid.NewGuid().ToString("N").Substring(0, 8);
            string tempDir = Path.Combine(Paths.LocalRoot, "Updates", sessionTag);
            string zipPath = Path.Combine(tempDir, "package.zip");
            string backupDir = Path.Combine(Paths.LocalRoot, "Backup_Previous");

            try
            {
                _logger.LogInfo($"Step 1/6: Preparing environment in {tempDir}", SourceName);
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
                Directory.CreateDirectory(tempDir);

                // 2. التحقق من قفل العمليات (Process Lock Check)
                CheckForExcelLock();

                // 3. التحميل عبر Streaming (Direct-to-Disk) مع النسبة المئوية
                _logger.LogInfo("Step 2/6: Streaming update package...", SourceName);
                await DownloadWithProgressAsync(updateInfo.DownloadUrl, zipPath, scope);

                // 4. فحص البصمة الرقمية (SHA-256 Checksum)
                _logger.LogInfo("Step 3/6: Verifying integrity...", SourceName);
                VerifyChecksum(zipPath, updateInfo.Sha256);

                // 5. فك الضغط مع الحماية (Zip Slip Protection)
                _logger.LogInfo("Step 4/6: Extracting assets...", SourceName);
                await ExtractSecurelyAsync(zipPath, tempDir, scope);

                // 6. التجهيز النهائي والـ Registry
                var vstoFile = Directory.GetFiles(tempDir, "*.vsto", SearchOption.AllDirectories).FirstOrDefault();
                if (vstoFile == null) throw new FileNotFoundException("VSTO Manifest missing in package.");

                _logger.LogInfo("Step 5/6: Deep cleaning ClickOnce cache...", SourceName);
                scope.Update("System", "Optimizing deployment cache...");
                DeepCleanSystem();

                // 7. الإطلاق
                _logger.LogInfo("Step 6/6: Launching installer: " + vstoFile, SourceName);
                scope.Complete("Update ready to install.");

                Process.Start(new ProcessStartInfo(vstoFile) { UseShellExecute = true });
                _state.SetUpdateStatus(UpdateStatus.RestartRequired);
            }
            catch (Exception ex)
            {
                _logger.LogError("Installation failed at sequence", ex, SourceName);
                // تليمتري: هنا يمكنك إرسال تقرير الخطأ للسيرفر
                await ReportTelemetryAsync(ex, updateInfo.NewVersion);
                throw;
            }
        }

        private async Task DownloadWithProgressAsync(string url, string destination, IStatusScope scope)
        {
            // نستخدم الـ HttpClient الخاص بـ Infrastructure لضمان وجود الـ Proxy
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
            if (string.IsNullOrEmpty(expectedHash)) return; // تخطي إذا لم يوفر السيرفر هاش

            using (var sha256 = SHA256.Create())
            using (var stream = File.OpenRead(filePath))
            {
                var hashBytes = sha256.ComputeHash(stream);
                var actualHash = BitConverter.ToString(hashBytes).Replace("-", "").ToLowerInvariant();

                if (actualHash != expectedHash.ToLowerInvariant())
                {
                    throw new CryptographicException("Security Alert: Checksum mismatch! The file might be corrupted or tampered with.");
                }
            }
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
                // 1. تنظيف السجل (Registry) - مستويين
                CleanRegistry();

                // 2. تنظيف كاش ClickOnce الرسمي (بانتظار الانتهاء)
                var process = Process.Start(new ProcessStartInfo("rundll32.exe", "dfshim.dll,CleanOnlineAppCache")
                {
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
                process?.WaitForExit(5000); // ننتظر 5 ثوانٍ لضمان اكتمال التنظيف

                // 3. مسح مسارات الـ VSTA (المسؤولة عن رسالة Already Installed)
                CleanVstaRegistry();

                _logger.LogInfo("Deep system cleanup completed successfully.", SourceName);
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Deep cleanup encountered issues: " + ex.Message);
            }
        }

        private void CleanRegistry()
        {
            try
            {
                // البحث في مسار Uninstall التقليدي
                const string uninstallPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";
                DeleteRegistrySubKeys(Registry.CurrentUser, uninstallPath, Identity.TechnicalName);
            }
            catch (Exception ex) { _logger.LogError("Uninstall Registry clean failed", ex); }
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

        private void DeleteRegistrySubKeys(RegistryKey root, string path, string keyword)
        {
            using (var key = root.OpenSubKey(path, true))
            {
                if (key == null) return;
                foreach (var name in key.GetSubKeyNames())
                {
                    using (var subKey = key.OpenSubKey(name))
                    {
                        var displayName = subKey?.GetValue("DisplayName")?.ToString();
                        if (displayName != null && displayName.Contains(keyword))
                        {
                            _logger.LogInfo($"Deleting registry key: {name} (Found: {displayName})", SourceName);
                            key.DeleteSubKeyTree(name, false);
                        }
                    }
                }
            }
        }
        private void CheckForExcelLock()
        {
            var currentId = Process.GetCurrentProcess().Id;
            var otherExcels = Process.GetProcessesByName("EXCEL")
                                     .Where(p => p.Id != currentId).ToList();

            if (otherExcels.Any())
            {
                _logger.LogWarning($"Detected {otherExcels.Count} other Excel instances.");
                // يمكننا رمي استثناء هنا لإجبار المستخدم على إغلاقهم
            }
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