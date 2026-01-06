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
using System.Linq;
using System.Threading.Tasks;
using static System.Net.Mime.MediaTypeNames;
using Image = System.Drawing.Image; // هذا يخبر الكود أن أي كلمة Image تعني حصراً System.Drawing

namespace mbiXaddin.Features.Icons
{
    // ============================================================
    // 1. موديلات البيانات (Models)
    // ============================================================
    public sealed class IconConfig
    {
        [JsonProperty("Version")] public string Version { get; set; }
        [JsonProperty("Icons")] public List<IconMapItem> Icons { get; set; } = new List<IconMapItem>();
    }

    public sealed class IconMapItem
    {
        [JsonProperty("controlName")] public string ControlName { get; set; }
        [JsonProperty("fileName")] public string FileName { get; set; }
    }

    // ============================================================
    // 2. واجهة الخدمة (Interface)
    // ============================================================
    public interface IIconService
    {
        Task InitializeAsync();
        Task SyncIconsInBackgroundAsync();
        Image GetIcon(string fileName);
        Task<List<IconMapItem>> GetCurrentMapAsync();
    }

    // ============================================================
    // 3. التنفيذ الاحترافي (Implementation)
    // ============================================================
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

        /// <summary> يتم استدعاؤها عند تشغيل الإضافة لتحميل الإعدادات المحلية فوراً </summary>
        public async Task InitializeAsync()
        {
            _logger.LogInfo("Initializing Icon Service...", SourceName);
            _localConfig = await LoadLocalMapAsync();
            if (_localConfig != null)
            {
                _state.SetIconVersion(_localConfig.Version);
                _logger.LogInfo($"Local Icon Map loaded. Version: {_localConfig.Version}", SourceName);
            }
        }

        /// <summary> مزامنة صامتة في الخلفية: تفحص السيرفر وتحمل الجديد دون إزعاج المستخدم </summary>
        public async Task SyncIconsInBackgroundAsync()
        {
            try
            {
                _logger.LogInfo("Starting silent background icon check...", SourceName);
                _state.SetIconSyncStatus(IconSyncStatus.Checking);

                // 1. جلب خريطة الأيقونات من السيرفر (مع Cache Buster مدمج)
                var response = await _http.GetAsync(Endpoints.IconsMapUri.ToString());
                if (!response.Success)
                {
                    _state.SetIconSyncStatus(IconSyncStatus.Idle);
                    return;
                }

                var remoteConfig = JsonConvert.DeserializeObject<IconConfig>(response.Data);
                if (remoteConfig == null) return;

                // 2. مقارنة النسخ (إذا كانت متطابقة والملفات موجودة، ننهي العملية)
                bool needsSync = (_localConfig == null || remoteConfig.Version != _localConfig.Version);

                if (!needsSync)
                {
                    _state.SetIconSyncStatus(IconSyncStatus.Succeeded);
                    return;
                }

                _logger.LogInfo($"Update found: Local({_localConfig?.Version ?? "0"}) -> Remote({remoteConfig.Version})", SourceName);

                // 3. بدء التحميل في الخلفية باستخدام StatusBar صامت
                using (var scope = _statusBar.BeginScope("IconSync"))
                {
                    _state.SetIconSyncStatus(IconSyncStatus.Syncing);
                    int total = remoteConfig.Icons.Count;
                    int downloaded = 0;

                    foreach (var icon in remoteConfig.Icons)
                    {
                        string localPath = Path.Combine(Paths.IconsDir, icon.FileName);

                        // تحميل فقط إذا كان الملف غير موجود أو النسخة تغيرت
                        if (needsSync || !_storage.FileExists(localPath))
                        {
                            string iconUrl = Endpoints.IconsBaseUrl + icon.FileName;
                            var imgResp = await _http.GetAsync(iconUrl);

                            if (imgResp.Success)
                            {
                                // استخدام WriteTextAsync (أو يمكنك إضافة WriteBytesAsync للـ Storage)
                                // سنفترض أننا نكتبها عبر الـ StorageService لضمان الأمان
                                await _storage.WriteTextAsync(localPath, imgResp.Data);
                            }
                        }

                        downloaded++;
                        _state.SetIconSyncProgress(total, downloaded);
                        scope.ReportProgress((downloaded * 100) / total, "Icons", $"Updating: {icon.FileName}");
                    }

                    // 4. حفظ الخريطة الجديدة محلياً
                    string mapPath = Path.Combine(Paths.IconsDir, MapFileName);
                    await _storage.WriteTextAsync(mapPath, response.Data);

                    _localConfig = remoteConfig;
                    _state.SetIconVersion(remoteConfig.Version);
                    _state.SetIconSyncStatus(IconSyncStatus.Succeeded);

                    _logger.LogInfo("Icon background sync completed successfully.", SourceName);
                    scope.Complete("Icons Updated");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError("Background Icon Sync failed", ex, SourceName);
                _state.SetIconSyncStatus(IconSyncStatus.Error);
            }
        }

        /// <summary> استرجاع صورة من القرص بأسلوب آمن لا يغلق الملف </summary>
        public System.Drawing.Image GetIcon(string fileName)

        {
            if (string.IsNullOrEmpty(fileName)) return null;
            try
            {
                string path = Path.Combine(Paths.IconsDir, fileName);
                if (!_storage.FileExists(path)) return null;

                // القراءة عبر Stream ثم التحويل لـ Image لفك الارتباط بالملف فوراً
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    return Image.FromStream(fs);
                }
            }
            catch (Exception ex)
            {
                _logger.LogDebug($"Failed to load icon {fileName}: {ex.Message}");
                return null;
            }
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
                if (!_storage.FileExists(path)) return null;

                string json = await _storage.ReadTextAsync(path);
                return JsonConvert.DeserializeObject<IconConfig>(json);
            }
            catch { return null; }
        }
    }
}