using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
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
        public string ErrorMessage { get; set; }
    }

    public interface IUpdateService
    {
        Task<UpdateCheckResult> CheckForUpdatesAsync();
        Task ExecuteFullInstallAsync(string downloadUrl, IStatusScope scope);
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
                _logger.LogInfo("Initiating update check...", SourceName);
                _state.SetUpdateStatus(UpdateStatus.Checking);

                // استخدام Endpoints الموحدة
                var response = await _http.GetAsync(Endpoints.VersionCheckUri.ToString());

                if (!response.Success)
                {
                    _state.SetUpdateError(response.ErrorMessage);
                    return new UpdateCheckResult { ErrorMessage = response.ErrorMessage };
                }

                var serverInfo = JsonConvert.DeserializeObject<UpdateServerInfo>(response.Data);
                if (serverInfo == null || string.IsNullOrEmpty(serverInfo.Version))
                {
                    const string err = "Server returned invalid version metadata.";
                    _state.SetUpdateError(err);
                    return new UpdateCheckResult { ErrorMessage = err };
                }

                Version.TryParse(Identity.Version, out var vLocal);
                Version.TryParse(serverInfo.Version, out var vServer);

                bool isAvailable = vServer > vLocal;

                if (isAvailable)
                {
                    _state.SetUpdateResult(serverInfo.Version, serverInfo.Url, serverInfo.Notes);
                    _logger.LogInfo($"Update found: {serverInfo.Version}", SourceName);
                }
                else
                {
                    // العودة لحالة Idle مع تحديث وقت آخر فحص
                    _state.SetUpdateStatus(UpdateStatus.Idle);
                    _logger.LogInfo("System is up to date.", SourceName);
                }

                return new UpdateCheckResult
                {
                    IsUpdateAvailable = isAvailable,
                    NewVersion = serverInfo.Version,
                    DownloadUrl = serverInfo.Url,
                    ReleaseNotes = serverInfo.Notes
                };
            }
            catch (Exception ex)
            {
                _logger.LogError("Update check failed exceptionally", ex, SourceName);
                _state.SetUpdateError("Check failed: " + ex.Message);
                return new UpdateCheckResult { ErrorMessage = ex.Message };
            }
        }

        public async Task ExecuteFullInstallAsync(string downloadUrl, IStatusScope scope)
        {
            if (string.IsNullOrEmpty(downloadUrl)) throw new ArgumentNullException(nameof(downloadUrl));

            _logger.LogInfo("Starting installation sequence...", SourceName);
            _state.SetUpdateStatus(UpdateStatus.Installing);

            string tempDir = Path.Combine(Paths.LocalRoot, "UpdateTemp");
            string zipPath = Path.Combine(tempDir, "update.zip");

            try
            {
                // 1. التحضير
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
                Directory.CreateDirectory(tempDir);

                // 2. التحميل باستخدام Infrastructure (لضمان عمل الـ Proxy والـ Progress)
                scope.Update("Downloader", "Fetching update package...");

                // ملاحظة: قمنا باستخدام ميثود مخصصة للتحميل الثنائي لضمان عدم تلف الـ Zip
                byte[] fileData;
                using (var client = new HttpClient()) // هنا نستخدم Handler من Infrastructure مستقبلاً
                {
                    fileData = await client.GetByteArrayAsync(downloadUrl);
                }
                File.WriteAllBytes(zipPath, fileData);

                // 3. فك الضغط
                scope.Update("Extractor", "Expanding assets...");
                await Task.Run(() => ZipFile.ExtractToDirectory(zipPath, tempDir));

                // 4. البحث عن ملف VSTO
                var vstoFile = Directory.GetFiles(tempDir, "*.vsto", SearchOption.AllDirectories).FirstOrDefault();
                if (vstoFile == null)
                    throw new FileNotFoundException("The update package is missing the .vsto manifest.");

                // 5. تنظيف السجل (registry) لضمان عدم حدوث تضارب ClickOnce
                scope.Update("System", "Cleaning deployment cache...");
                CleanRegistry();

                // 6. التشغيل النهائي
                scope.Update("Installer", "Launching VSTO wizard...");
                _logger.LogInfo("Launching VSTO installer: " + vstoFile, SourceName);

                // إشعار المستخدم عبر الـ Status Bar بالنهاية الناجحة قبل الإطلاق
                scope.Complete("Update package ready.");

                Process.Start(new ProcessStartInfo(vstoFile) { UseShellExecute = true });
                _state.SetUpdateStatus(UpdateStatus.RestartRequired);


            }
            catch (Exception ex)
            {
                _logger.LogError("Installation sequence failed", ex, SourceName);
                _state.SetUpdateError(ex.Message);
                throw; // لإتاحة الفرصة للـ Command لعرض MessageBox
            }
        }

        /// <summary>
        /// يقوم بحذف مدخلات الإضافة من سجل الويندوز لضمان تثبيت نظيف.
        /// </summary>
        private void CleanRegistry()
        {
            try
            {

                const string path = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";
                using (var rootKey = Registry.CurrentUser.OpenSubKey(path, true))
                {
                    if (rootKey == null) return;
                    foreach (var name in rootKey.GetSubKeyNames())
                    {
                        using (var subKey = rootKey.OpenSubKey(name))
                        {
                            var displayName = subKey?.GetValue("DisplayName")?.ToString();
                            if (displayName != null && displayName.Contains(Identity.TechnicalName))
                            {
                                _logger.LogInfo($"Cleaning registry key: {name} (Found: {displayName})", SourceName);
                                rootKey.DeleteSubKeyTree(name, false);
                                break;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Registry cleanup skipped or failed: " + ex.Message, SourceName);
            }
        }

        private class UpdateServerInfo
        {
            [JsonProperty("version")] public string Version { get; set; }
            [JsonProperty("url")] public string Url { get; set; }
            [JsonProperty("notes")] public string Notes { get; set; }
        }
    }
}