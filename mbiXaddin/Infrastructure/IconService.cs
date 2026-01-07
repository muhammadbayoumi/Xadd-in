using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Storage;
using mbiXaddin.Infrastructure.UI;
using Microsoft.Office.Tools.Ribbon;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Threading.Tasks;
using Image = System.Drawing.Image;

namespace mbiXaddin.Features.Icons
{
    // ============================================================
    // 1. موديلات البيانات (مطابقة للـ JSON الخاص بك بدقة)
    // ============================================================
    public sealed class IconConfig
    {
        [JsonProperty("Version")] public string Version { get; set; }
        [JsonProperty("Icons")] public List<IconMapItem> Icons { get; set; } = new List<IconMapItem>();
    }

    public sealed class IconMapItem
    {
        [JsonProperty("ControlName")] public string ControlName { get; set; }
        [JsonProperty("FileName")] public string FileName { get; set; }
    }

    public interface IIconService
    {
        Task InitializeAsync();
        Task SyncIconsInBackgroundAsync();
        Image GetIcon(string fileName);
        Task<List<IconMapItem>> GetCurrentMapAsync();
        void ApplyAndAuditIcons(Microsoft.Office.Tools.Ribbon.RibbonBase ribbon);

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
        /// المرحلة 1: تحميل الإعدادات المحلية (Storage First)
        /// </summary>
        public async Task InitializeAsync()
        {
            _logger.LogDebug("Starting Phase 1: Local Storage Discovery...", SourceName);

            _localConfig = await LoadLocalMapAsync();

            if (_localConfig != null)
            {
                _state.SetIconVersion(_localConfig.Version);
                _logger.LogInfo($"Local Icon Manifest loaded. Version: {_localConfig.Version} | Icons Count: {_localConfig.Icons.Count}", SourceName);
            }
            else
            {
                _logger.LogWarning("No local icon manifest found. System will wait for background sync.", SourceName);
                _state.SetIconVersion("0.0");
            }
        }

        /// <summary> 
        /// المرحلة 2: المزامنة الصامتة مع معالجة ذكية للأخطاء والنسخ
        /// </summary>
        public async Task SyncIconsInBackgroundAsync()
        {
            // ابدأ النطاق الرئيسي للمزامنة
            using (var scope = _statusBar.BeginScope("Icon Sync"))
            {
                try
                {
                    _logger.LogDebug("Starting Phase 2: Remote Integrity Check...", SourceName);
                    _state.SetIconSyncStatus(IconSyncStatus.Checking);

                    // 1. فحص التحديثات من السيرفر
                    scope.Update("Server", "Checking for remote updates...");

                    var response = await _http.GetAsync(Endpoints.IconsMapUri.ToString());
                    if (!response.Success)
                    {
                        _logger.LogWarning($"Icon sync aborted: Server unreachable. Details: {response.ErrorMessage}", SourceName);
                        _state.SetIconSyncStatus(IconSyncStatus.Idle);
                        scope.Complete("Sync aborted: Server unreachable.");
                        return;
                    }

                    var remoteConfig = JsonConvert.DeserializeObject<IconConfig>(response.Data);
                    if (remoteConfig == null)
                    {
                        _logger.LogError("Critical Error: Failed to parse remote icon JSON.", null, SourceName);
                        _state.SetIconSyncStatus(IconSyncStatus.Error);
                        return;
                    }

                    // 2. المقارنة الذكية (الإصدار + وجود الملفات)
                    bool versionMismatch = (_localConfig == null || remoteConfig.Version != _localConfig.Version);
                    _logger.LogDebug($"Version Check: Local({_localConfig?.Version ?? "N/A"}) vs Remote({remoteConfig.Version})", SourceName);

                    if (!versionMismatch)
                    {
                        _logger.LogInfo("Icon versions match. System is Up-to-Date.", SourceName);
                        _state.SetIconSyncStatus(IconSyncStatus.UpToDate);
                        scope.Complete("Icons are up to date (v" + remoteConfig.Version + ")");
                        return;
                    }

                    _logger.LogInfo($"New Icon Assets detected (v{remoteConfig.Version}). Initializing download pipeline...", SourceName);
                    _state.SetIconSyncStatus(IconSyncStatus.Syncing);

                    // 3. بدء عملية التحميل (Streaming Pipeline)
                    int total = remoteConfig.Icons.Count;
                    int downloadedCount = 0;
                    int failedCount = 0;

                    using (var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) })
                    {
                        client.DefaultRequestHeaders.Add("User-Agent", "mbiXaddin-Client");

                        foreach (var icon in remoteConfig.Icons)
                        {
                            downloadedCount++;
                            int percent = (downloadedCount * 100) / total;

                            // تحديث شريط الحالة الاحترافي: [Icon Sync | Downloading | Percent | filename]
                            scope.ReportProgress(percent, "Downloading Assets", $"File: {icon.FileName}");

                            try
                            {
                                string localPath = Path.Combine(Paths.IconsDir, icon.FileName);

                                // تحميل الملف فقط إذا كان النسخة جديدة أو الملف مفقود
                                if (versionMismatch || !_storage.FileExists(localPath))
                                {
                                    string iconUrl = Endpoints.IconsBaseUrl + icon.FileName;
                                    _logger.LogDebug($"Downloading asset: {icon.FileName} from {iconUrl}", SourceName);

                                    var imageData = await client.GetByteArrayAsync(iconUrl);

                                    if (imageData != null && imageData.Length > 0)
                                    {
                                        // حماية عملية الكتابة
                                        File.WriteAllBytes(localPath, imageData);
                                        _logger.LogDebug($"Saved: {icon.FileName} ({imageData.Length} bytes)", SourceName);
                                    }
                                }
                            }
                            catch (Exception iconEx)
                            {
                                failedCount++;
                                _logger.LogWarning($"Failed to sync icon [{icon.FileName}]: {iconEx.Message}", SourceName);
                            }

                            // تحديث الحالة المركزية للعدادات لكي تظهر في الـ Ribbon أيضاً
                            _state.SetIconSyncProgress(total, downloadedCount);
                        }
                    }

                    // 4. التحديث النهائي لملف الخريطة (JSON Map)
                    scope.Update("Finalizing", "Updating local manifest...");
                    string mapPath = Path.Combine(Paths.IconsDir, MapFileName);
                    await _storage.WriteTextAsync(mapPath, response.Data);

                    _logger.LogInfo($"Sync Finished. Total: {total}, Failed: {failedCount}. Assets ready for next launch.", SourceName);

                    // تحديث الإصدار في الحالة المركزية
                    _state.SetIconVersion(remoteConfig.Version);
                    _state.SetIconSyncStatus(IconSyncStatus.Succeeded);

                    // إنهاء النطاق برسالة نجاح احترافية (ستختفي تلقائياً بعد 3 ثوانٍ)
                    scope.Complete($"Sync Succeeded: {total - failedCount} assets updated to v{remoteConfig.Version}");
                }
                catch (Exception ex)
                {
                    _logger.LogError("Icon Synchronization Pipeline crashed.", ex, SourceName);
                    _state.SetIconSyncStatus(IconSyncStatus.Error);
                    scope.Complete("Sync Failed: Check logs for details.");
                }
            }
        }
        /// <summary> جلب أيقونة من القرص مع حماية كاملة ضد قفل الملفات </summary>
        public Image GetIcon(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return null;

            string path = Path.Combine(Paths.IconsDir, fileName);

            try
            {
                if (!File.Exists(path))
                {
                    _logger.LogDebug($"Request Ignored: Icon file {fileName} does not exist on disk.", SourceName);
                    return null;
                }

                // استخدام FileShare.Read لضمان إمكانية قراءة الملف حتى لو كان برنامج آخر يفحصه
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    // نسخ البيانات لـ MemoryStream لقطع الاتصال الفيزيائي بالملف فوراً
                    using (var ms = new MemoryStream())
                    {
                        fs.CopyTo(ms);
                        ms.Position = 0;
                        return Image.FromStream(ms);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning($"Physical Load Failure: Icon {fileName} could not be rendered. Error: {ex.Message}", SourceName);
                return null;
            }
        }

        public async Task<List<IconMapItem>> GetCurrentMapAsync()
        {
            if (_localConfig == null)
            {
                _logger.LogDebug("Map requested but not loaded. Attempting emergency local load...", SourceName);
                await LoadLocalMapAsync();
            }
            return _localConfig?.Icons ?? new List<IconMapItem>();
        }



        public void ApplyAndAuditIcons(Microsoft.Office.Tools.Ribbon.RibbonBase ribbon)
        {
            // 1. تحديد ما إذا كان يجب إظهار واجهة المستخدم بناءً على مصدر العملية
            // إذا كان الأصل هو UserAction (ضغط زر) ستظهر، إذا كان Background (إقلاع) ستكون صامتة
            bool shouldShowUi = _state.Snapshot.Origin == AddinOrigin.UserAction;

            // ابدأ نطاق عمل احترافي في شريط الحالة
            using (var scope = shouldShowUi ? _statusBar.BeginScope("UI Manager") : null)
            {
                try
                {
                    _logger.LogDebug("Starting UI Icon Audit and Application phase...", SourceName);

                    // تحديث شريط الحالة ليعرف المستخدم أن النظام يقوم بتهيئة الأزرار
                    scope?.Update("Icons", "Mapping assets to ribbon buttons...");

                    // 1. جلب الخريطة المحلية (Local Map)
                    var map = GetCurrentMapAsync().GetAwaiter().GetResult();
                    if (map == null || map.Count == 0)
                    {
                        _logger.LogWarning("Audit aborted: Local icon map is empty or could not be loaded.", SourceName);
                        scope.Complete("Icons: Map not found.");
                        return;
                    }

                    // 2. الوصول لكافة حقول الريبون عبر Reflection
                    var fields = ribbon.GetType().GetFields(BindingFlags.Instance |
                                                           BindingFlags.NonPublic |
                                                           BindingFlags.Public);

                    int found = 0;
                    int missing = 0;
                    var matchedControlNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                    foreach (var field in fields)
                    {
                        // فحص ما إذا كان الحقل يمثل زر ريبون (RibbonButton)
                        if (typeof(RibbonButton).IsAssignableFrom(field.FieldType))
                        {
                            var button = (RibbonButton)field.GetValue(ribbon);
                            if (button == null) continue;

                            // 3. محرك البحث الذكي (يطابق اسم المتغير البرمجي OR نص الـ Label الظاهر)
                            var iconEntry = map.Find(x =>
                                string.Equals(x.ControlName, field.Name, StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(x.ControlName, button.Label, StringComparison.OrdinalIgnoreCase));

                            if (iconEntry != null)
                            {
                                var img = GetIcon(iconEntry.FileName);
                                if (img != null)
                                {
                                    // تطبيق الصورة على الزر
                                    button.Image = img;
                                    button.ShowImage = true;

                                    found++;
                                    matchedControlNames.Add(iconEntry.ControlName);

                                    _logger.LogDebug($"SUCCESS: Button [{button.Label}] linked to [{iconEntry.FileName}]", SourceName);
                                }
                                else
                                {
                                    missing++;
                                    _logger.LogWarning($"FILE MISSING: Entry found for [{button.Label}] but file [{iconEntry.FileName}] is absent from disk.", SourceName);
                                }
                            }
                            else
                            {
                                // الزر موجود في الريبون ولكن ليس له تعريف في ملف الـ JSON
                                missing++;
                            }
                        }
                    }

                    // 4. حساب الأيقونات اليتيمة (تعريفات في JSON لا يقابلها أزرار فعلية في الريبون الحالي)
                    int orphans = map.Count - matchedControlNames.Count;

                    // 5. تحديث الحالة المركزية (AddinState) بالأرقام التي تم جمعها
                    _state.SetIconStats(found, missing, orphans);

                    _logger.LogInfo($"Icon Audit Finished | Found: {found} | Missing: {missing} | Orphans: {orphans}", SourceName);

                    // إظهار رسالة النجاح في شريط الحالة (ستختفي تلقائياً بعد 3 ثوانٍ بفضل StatusBarService)
                    scope?.Complete($"UI Ready: {found} icons applied successfully.");
                }
                catch (Exception ex)
                {
                    _logger.LogError("Critical error during ApplyAndAuditIcons implementation.", ex, SourceName);
                    scope?.Complete("UI Icons: Application failed.");
                }
            }
        }
        private async Task<IconConfig> LoadLocalMapAsync()
        {
            try
            {
                string path = Path.Combine(Paths.IconsDir, MapFileName);
                if (!File.Exists(path)) return null;

                _logger.LogDebug($"Reading local manifest: {path}", SourceName);
                string json = File.ReadAllText(path);

                if (string.IsNullOrWhiteSpace(json)) return null;

                var config = JsonConvert.DeserializeObject<IconConfig>(json);
                return config;
            }
            catch (Exception ex)
            {
                _logger.LogError("Failed to read local icons_map.json", ex, SourceName);
                return null;
            }
        }
    }
}