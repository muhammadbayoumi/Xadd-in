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
                var response = await _http.GetAsync(Endpoints.VersionCheckUri.ToString());
                if (!response.Success) return new UpdateCheckResult { ErrorMessage = "Server unreachable" };

                var serverInfo = JsonConvert.DeserializeObject<UpdateServerInfo>(response.Data);
                if (serverInfo == null) return new UpdateCheckResult { ErrorMessage = "Invalid data" };

                Version.TryParse(Identity.Version, out var vLocal);
                Version.TryParse(serverInfo.Version, out var vServer);

                return new UpdateCheckResult
                {
                    IsUpdateAvailable = vServer > vLocal,
                    NewVersion = serverInfo.Version,
                    DownloadUrl = serverInfo.Url,
                    ReleaseNotes = serverInfo.Notes
                };
            }
            catch (Exception ex)
            {
                _logger.LogError("Check failed", ex);
                return new UpdateCheckResult { ErrorMessage = ex.Message };
            }
        }

        public async Task ExecuteFullInstallAsync(string downloadUrl, IStatusScope scope)
        {
            _state.SetSync(SyncStatus.Running);
            string tempDir = Path.Combine(Paths.LocalRoot, "UpdateTemp");
            string zipPath = Path.Combine(tempDir, "update.zip");

            try
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
                Directory.CreateDirectory(tempDir);

                scope.Update("Downloading...");
                using (var client = new HttpClient())
                {
                    var data = await client.GetByteArrayAsync(downloadUrl);
                    File.WriteAllBytes(zipPath, data);
                }

                scope.Update("Extracting...");
                ZipFile.ExtractToDirectory(zipPath, tempDir);

                var vstoFile = Directory.GetFiles(tempDir, "*.vsto", SearchOption.AllDirectories).FirstOrDefault();
                if (vstoFile == null) throw new FileNotFoundException("VSTO file not found.");

                // الحذف الذكي في آخر لحظة
                scope.Update("Cleaning registry...");
                CleanRegistry();

                scope.Update("Launching Installer...");
                Process.Start(new ProcessStartInfo(vstoFile) { UseShellExecute = true });
            }
            finally { _state.SetSync(SyncStatus.Idle); }
        }

        private void CleanRegistry()
        {
            try
            {
                string path = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";
                using (var rootKey = Registry.CurrentUser.OpenSubKey(path, true))
                {
                    if (rootKey == null) return;
                    foreach (var name in rootKey.GetSubKeyNames())
                    {
                        using (var subKey = rootKey.OpenSubKey(name))
                        {
                            if (subKey?.GetValue("DisplayName")?.ToString().Contains(Identity.TechnicalName) == true)
                            {
                                rootKey.DeleteSubKeyTree(name, false);
                                break;
                            }
                        }
                    }
                }
            }
            catch { }
        }

        private class UpdateServerInfo
        {
            [JsonProperty("version")] public string Version { get; set; }
            [JsonProperty("url")] public string Url { get; set; }
            [JsonProperty("notes")] public string Notes { get; set; }
        }
    }
}