using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Storage;
using mbiXaddin.Infrastructure.UI;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net.Http; // تم استدعاؤه لمعالجة الصور كـ Bytes
using System.Threading.Tasks;
using Image = System.Drawing.Image;

namespace mbiXaddin.Features.Icons
{
    // ============================================================
    // 1. موديلات البيانات (تحديث الأسماء لتطابق الـ JSON بدقة)
    // ============================================================
    public sealed class IconConfig
    {
        [JsonProperty("Version")] public string Version { get; set; }
        [JsonProperty("Icons")] public List<IconMapItem> Icons { get; set; } = new List<IconMapItem>();
    }

    public sealed class IconMapItem
    {
        [JsonProperty("ControlName")] public string ControlName { get; set; } // حرف C كبير
        [JsonProperty("FileName")] public string FileName { get; set; }       // حرف F كبير
    }

    public interface IIconService
    {
        Task InitializeAsync();
        Task SyncIconsInBackgroundAsync();
        Image GetIcon(string fileName);
        Task<List<IconMapItem>> GetCurrentMapAsync();
    }

    public sealed class IconService : IIconService
    {
        private const string SourceName = "IconService";
        private const string MapFileName = "icons_map.json";

        private readonly IHttpClientService _http;
        private readonly IStorageService _storage;
        private readonly ILoggerService _logger;
        private readonly IAddinState _state;
        private readonly IStatusBarService _statusBar;

        private IconConfig _localConfig;

        public IconService(
            IHttpClientService http,
            IStorageService storage,
            ILoggerService logger,
            IAddinState state,
            IStatusBarService statusBar)
        {
            _http = http;
            _storage = storage;
            _logger = logger;
            _state = state;
            _statusBar = statusBar;
        }

        /// <summary> 
        /// المرحلة 1: التحميل من التخزين المحلي فقط (Storage First)
        /// هذا يضمن ظهور الأيقونات القديمة فوراً دون انتظار الإنترنت
        /// </summary>
        public async Task InitializeAsync()
        {
            _logger.LogInfo("Step 1: Loading Icons from Storage...", SourceName);
            _localConfig = await LoadLocalMapAsync();
            if (_localConfig != null)
            {
                _state.SetIconVersion(_localConfig.Version);
                _logger.LogInfo($"Local icons loaded. Version: {_localConfig.Version}", SourceName);
            }
        }

        /// <summary> 
        /// المرحلة 2: فحص الإنترنت والتحميل الصامت (Background Sync)
        /// تترك إعادة الرسم للمرة القادمة كما طلبت
        /// </summary>
        public async Task SyncIconsInBackgroundAsync()
        {
            try
            {
                _logger.LogInfo("Step 2: Starting background integrity check...", SourceName);
                _state.SetIconSyncStatus(IconSyncStatus.Checking);

                var response = await _http.GetAsync(Endpoints.IconsMapUri.ToString());
                if (!response.Success)
                {
                    _state.SetIconSyncStatus(IconSyncStatus.Idle);
                    return;
                }

                var remoteConfig = JsonConvert.DeserializeObject<IconConfig>(response.Data);
                if (remoteConfig == null) return;

                // التحقق من الإصدار
                bool isNewVersion = (_localConfig == null || remoteConfig.Version != _localConfig.Version);

                if (!isNewVersion)
                {
                    _logger.LogInfo("No new icon version found.", SourceName);
                    _state.SetIconSyncStatus(IconSyncStatus.Succeeded);
                    return;
                }

                _logger.LogInfo($"Update found! Local({_localConfig?.Version ?? "0"}) -> Remote({remoteConfig.Version})", SourceName);

                using (var scope = _statusBar.BeginScope("IconSync"))
                {
                    _state.SetIconSyncStatus(IconSyncStatus.Syncing);
                    int total = remoteConfig.Icons.Count;
                    int downloaded = 0;

                    // ملاحظة تقنية: الأيقونات ملفات Binary، لذا سنستخدم HttpClient مباشر للتحميل 
                    // لأن IHttpClientService مصمم حالياً ليعيد نصوص JSON فقط
                    using (var client = new HttpClient())
                    {
                        foreach (var icon in remoteConfig.Icons)
                        {
                            string localPath = Path.Combine(Paths.IconsDir, icon.FileName);

                            // نحمل فقط إذا كانت النسخة جديدة أو الملف مفقود
                            if (isNewVersion || !_storage.FileExists(localPath))
                            {
                                try
                                {
                                    string iconUrl = Endpoints.IconsBaseUrl + icon.FileName;
                                    byte[] imageData = await client.GetByteArrayAsync(iconUrl);

                                    // حفظ البيانات الثنائية مباشرة على القرص
                                    File.WriteAllBytes(localPath, imageData);
                                }
                                catch (Exception ex) { _logger.LogWarning($"Failed to download {icon.FileName}: {ex.Message}"); }
                            }

                            downloaded++;
                            _state.SetIconSyncProgress(total, downloaded);
                            scope.ReportProgress((downloaded * 100) / total, "Icons", $"Updating Assets...");
                        }
                    }

                    // حفظ خريطة الأيقونات الجديدة (المرحلة الأخيرة)
                    string mapPath = Path.Combine(Paths.IconsDir, MapFileName);
                    await _storage.WriteTextAsync(mapPath, response.Data);

                    _state.SetIconSyncStatus(IconSyncStatus.Succeeded);
                    _logger.LogInfo("Sync complete. New assets stored for next launch.", SourceName);
                    scope.Complete("Icons Synchronized");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError("Silent sync failed", ex, SourceName);
                _state.SetIconSyncStatus(IconSyncStatus.Error);
            }
        }

        public Image GetIcon(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return null;
            try
            {
                string path = Path.Combine(Paths.IconsDir, fileName);
                if (!File.Exists(path)) return null;

                // القراءة باستخدام MemoryStream لفك الارتباط بالملف (No Locking)
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    return Image.FromStream(fs);
                }
            }
            catch { return null; }
        }

        public async Task<List<IconMapItem>> GetCurrentMapAsync()
        {
            if (_localConfig == null) await LoadLocalMapAsync();
            return _localConfig?.Icons ?? new List<IconMapItem>();
        }

        private async Task<IconConfig> LoadLocalMapAsync()
        {
            try
            {
                string path = Path.Combine(Paths.IconsDir, MapFileName);
                if (!File.Exists(path)) return null;

                string json = File.ReadAllText(path);
                return JsonConvert.DeserializeObject<IconConfig>(json);
            }
            catch { return null; }
        }
    }
}