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

                            // 1. تحديث شريط الحالة الاحترافي
                            scope.ReportProgress(percent, "Processing Assets", $"Item: {icon.FileName}");

                            // 2. التحقق: هل الأيقونة داخلية (Office ID) أم ملف يحتاج تحميل؟
                            // إذا كان الاسم لا يحتوي على نقطة (امتداد)، نعتبره كود داخلي ونتخطى التحميل
                            if (string.IsNullOrEmpty(icon.FileName) || !icon.FileName.Contains("."))
                            {
                                _logger.LogDebug($"Asset [{icon.FileName}] recognized as internal Office ID. Skipping download.", SourceName);

                                // تحديث الحالة المركزية لضمان مزامنة العدادات في الريبون وتخطي الطلب
                                _state.SetIconSyncProgress(total, downloadedCount);
                                continue;
                            }

                            // 3. محاولة تحميل الملفات الخارجية فقط
                            try
                            {
                                string localPath = Path.Combine(Paths.IconsDir, icon.FileName);

                                // تحميل الملف فقط إذا كان هناك اختلاف في الإصدار أو الملف مفقود فيزيائياً
                                if (versionMismatch || !_storage.FileExists(localPath))
                                {
                                    string iconUrl = Endpoints.IconsBaseUrl + icon.FileName;
                                    _logger.LogDebug($"Downloading asset: {icon.FileName} from {iconUrl}", SourceName);

                                    var imageData = await client.GetByteArrayAsync(iconUrl);

                                    if (imageData != null && imageData.Length > 0)
                                    {
                                        // كتابة الملف على القرص
                                        File.WriteAllBytes(localPath, imageData);
                                        _logger.LogDebug($"Successfully saved: {icon.FileName} ({imageData.Length} bytes)", SourceName);
                                    }
                                }
                            }
                            catch (Exception iconEx)
                            {
                                failedCount++;
                                _logger.LogWarning($"Failed to sync icon file [{icon.FileName}]: {iconEx.Message}", SourceName);
                            }

                            // 4. تحديث الحالة المركزية للعدادات (للتأثير على واجهة الريبون)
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
            try
            {
                var map = GetCurrentMapAsync().GetAwaiter().GetResult();
                if (map == null) return;

                var fields = ribbon.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

                foreach (var field in fields)
                {
                    if (typeof(RibbonButton).IsAssignableFrom(field.FieldType))
                    {
                        var button = (RibbonButton)field.GetValue(ribbon);
                        if (button == null) continue;

                        var iconEntry = map.Find(x => string.Equals(x.ControlName, field.Name, StringComparison.OrdinalIgnoreCase) ||
                                                     string.Equals(x.ControlName, button.Label, StringComparison.OrdinalIgnoreCase));

                        if (iconEntry != null)
                        {
                            string target = iconEntry.FileName;
                            bool isInternal = !target.Contains(".");

                            // --- الخطوة 1: التصفير الشامل لثلاث خصائص (هذا هو السر) ---
                            button.Image = null;
                            button.OfficeImageId = null;
                            try { button.GetType().GetProperty("ImageName")?.SetValue(button, null); } catch { }

                            if (isInternal)
                            {
                                // --- الخطوة 2: تطبيق أيقونة مايكروسوفت ---
                                // تأكد من أن الاسم صحيح (مثلاً FileSave أو ContactCard)
                                button.OfficeImageId = target;
                                button.ShowImage = true;

                                _logger.LogDebug($"[MSO-APPLIED] {button.Label} -> ID: {target}", SourceName);
                            }
                            else
                            {
                                // --- الخطوة 3: تطبيق صورة خارجية مع التحجيم ---
                                var rawImg = GetIcon(target);
                                if (rawImg != null)
                                {
                                    button.Image = ResizeImage(rawImg, 32, 32);
                                    button.ShowImage = true;
                                    _logger.LogDebug($"[FILE-APPLIED] {button.Label} -> {target}", SourceName);
                                }
                            }

                            // --- الخطوة 4: إجبار الزر على إعادة الحساب (Refresh) ---
                            // تغيير الحجم مؤقتاً أو النص يجبر إكسيل على سحب الأيقونة من المكتبة الداخلية
                            string tempLabel = button.Label;
                            button.Label = " ";
                            button.Label = tempLabel;
                        }
                    }
                }

                // تحديث واجهة أوفيس بالكامل
                if (ribbon.RibbonUI != null)
                {
                    ribbon.RibbonUI.Invalidate();
                }
            }
            catch (Exception ex) { _logger.LogError("Audit Core Failure", ex, SourceName); }
        }

        // دالة مساعدة لتحجيم الصور (حل مشكلة الـ 512x512)
        private Image ResizeImage(Image img, int width, int height)
        {
            var destImage = new Bitmap(width, height);

            try
            {
                destImage.SetResolution(img.HorizontalResolution, img.VerticalResolution);

                using (var graphics = Graphics.FromImage(destImage))
                {
                    // إعدادات جودة عالية للتحجيم
                    graphics.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceOver;
                    graphics.CompositingQuality = System.Drawing.Drawing2D.CompositingQuality.HighQuality;
                    graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
                    graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;

                    // رسم الصورة بالحجم الجديد 32x32
                    graphics.DrawImage(img, new Rectangle(0, 0, width, height));
                }
            }
            catch
            {
                return img; // في حال فشل التحجيم، نعود بالصورة الأصلية كخطة بديلة
            }

            return destImage;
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