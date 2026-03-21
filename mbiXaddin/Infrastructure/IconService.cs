using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Caching;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Storage;
using mbiXaddin.Infrastructure.UI;
using Microsoft.Office.Tools.Ribbon;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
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
        [JsonProperty("ForceRefresh")] public bool ForceRefresh { get; set; }

    }

    public sealed class IconMapItem
    {
        [JsonProperty("ControlName")] public string ControlName { get; set; }
        [JsonProperty("FileName")] public string FileName { get; set; }

        [JsonProperty("ForceRefresh")] public bool ForceRefresh { get; set; }
    }

    public interface IIconService
    {
        Task InitializeAsync();
        Task SyncIconsInBackgroundAsync();
        Image GetIcon(string fileName, bool isLarge);
        Task<List<IconMapItem>> GetCurrentMapAsync();
        void ApplyAndAuditIcons(Microsoft.Office.Tools.Ribbon.RibbonBase ribbon);
        bool IsManifestLoaded { get; } // ← إضافة
    }
    public sealed class IconService : IIconService, IDisposable
    {
        private const string SourceName = "IconService";
        private const string MapFileName = "icons_map.json";

        private readonly IHttpClientService _http;
        private readonly IStorageService _storage;
        private readonly ILoggerService _logger;
        private readonly IAddinState _state;
        private readonly IStatusBarService _statusBar;
        private readonly ICacheService _cache; // تمت الإضافة

        private IconConfig _localConfig;
        public bool IsManifestLoaded => _localConfig?.Icons != null && _localConfig.Icons.Count > 0;

        // إضافة هذا القاموس الثابت (Static) لتخزين حقول الأزرار لمرة واحدة فقط
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, FieldInfo[]> _ribbonButtonsCache
            = new System.Collections.Concurrent.ConcurrentDictionary<Type, FieldInfo[]>();


        // 1. المشيد المكتمل (Dependency Injection)
        public IconService(
            IHttpClientService http,
            IStorageService storage,
            ILoggerService logger,
            IAddinState state,
            IStatusBarService statusBar,
            ICacheService cache) // تم الحقن هنا
        {
            _http = http;
            _storage = storage;
            _logger = logger;
            _state = state;
            _statusBar = statusBar;
            _cache = cache;
        }

        // 2. مولد مفاتيح الكاش الموحد (لضمان التطابق)
        private string GetCacheKey(string fileName, int size) => $"UI_Icon_{fileName}_{size}";
        /// <summary> 
        /// المرحلة 1: تحميل الإعدادات المحلية (Storage First)
        /// </summary>
        /// <summary> 
        /// المرحلة 1: اكتشاف الإعدادات المحلية وتحضير محرك الأيقونات للعمل.
        /// تم تطويرها لضمان استقرار الواجهة حتى في حالة فقدان الملفات.
        /// </summary>
        public async Task InitializeAsync()
        {
            string context = "IconInit";
            _logger.LogInfo(">>> Phase 1: Initiating Local Asset Discovery <<<", context);

            try
            {
                // 1. محاولة تحميل الخريطة من القرص الصلب (نظام التشغيل)
                _localConfig = await LoadLocalMapAsync();

                // 2. التحقق الذكي من محتوى الملف (Validation)
                if (_localConfig != null && _localConfig.Icons != null && _localConfig.Icons.Count > 0)
                {
                    // تحديث إصدار الأيقونات في الحالة المركزية للتطبيق
                    _state.SetIconVersion(_localConfig.Version);

                    // إبلاغ النظام بأن الأيقونات المحلية جاهزة للعرض الفوري
                    _state.SetIconSyncStatus(IconSyncStatus.UpToDate);

                    _logger.LogInfo($"Icon Engine Ready: v{_localConfig.Version} found with {_localConfig.Icons.Count} defined assets.", context);
                }
                else
                {
                    // حالة: الملف موجود لكنه فارغ أو غير موجود أصلاً
                    _logger.LogWarning("Manifest Discovery: No local icons found. Engine will start in 'Standby' mode.", context);

                    // ضبط الإصدار على 0.0 لإجبار نظام المزامنة لاحقاً على تحميل كل شيء
                    _state.SetIconVersion("0.0");
                    _state.SetIconSyncStatus(IconSyncStatus.Idle);

                    // تأمين الكائن لمنع حدوث NullReferenceException في دوال أخرى
                    if (_localConfig == null) _localConfig = new IconConfig { Version = "0.0", Icons = new List<IconMapItem>() };
                }
            }
            catch (Exception ex)
            {
                // حماية النظام من الانهيار في مرحلة التشغيل (Startup)
                _logger.LogError("Critical failure during Icon Engine initialization.", ex, context);

                // ضبط حالة الطوارئ
                _state.SetIconVersion("0.0");
                _state.SetIconSyncStatus(IconSyncStatus.Error);
            }
            finally
            {
                _logger.LogDebug("Phase 1 Complete: Asset Discovery logic finished.", context);
            }
        }

        /// <summary> 
        /// المرحلة 2: المزامنة الصامتة مع معالجة ذكية للأخطاء والنسخ
        /// </summary>
        public async Task SyncIconsInBackgroundAsync()
        {
            string context = "IconSyncEngine";
            _logger.LogInfo(">>> Initiating Global Icon Synchronization Pipeline <<<", context);

            using (var scope = _statusBar.BeginScope("Icon Sync"))
            {
                try
                {
                    _state.SetIconSyncStatus(IconSyncStatus.Checking);
                    scope.Update("Server", "Checking for remote updates...");

                    // 1. جلب الخريطة من السيرفر عبر _http المُحقون
                    var response = await _http.GetAsync(Endpoints.IconsMapUri.ToString());
                    if (!response.Success)
                    {
                        _logger.LogWarning("Sync Aborted: Remote manifest unreachable (Offline).", context);
                        var finalStatus = IsManifestLoaded ? IconSyncStatus.UpToDate : IconSyncStatus.Error;
                        _state.SetIconSyncStatus(finalStatus);
                        scope.Complete("Sync suspended (Offline mode)");
                        return;
                    }

                    var remoteConfig = JsonConvert.DeserializeObject<IconConfig>(response.Data);
                    if (remoteConfig == null || remoteConfig.Icons == null)
                        throw new Exception("Incompatible or corrupted remote manifest.");

                    // 2. تحليل الفوارق (Diff Analysis)
                    bool versionMismatch = (_localConfig == null || remoteConfig.Version != _localConfig.Version);
                    bool globalForce = remoteConfig.ForceRefresh;
                    bool hasIndividualForce = remoteConfig.Icons.Any(x => x.ForceRefresh);

                    _logger.LogInfo($"Version Check: Local[{_localConfig?.Version ?? "0"}] -> Remote[{remoteConfig.Version}]", context);

                    if (!versionMismatch && !globalForce && !hasIndividualForce)
                    {
                        _logger.LogInfo("Sync Skipped: Versions match and no ForceRefresh flagged.", context);
                        _state.SetIconSyncStatus(IconSyncStatus.UpToDate);
                        scope.Complete("Up to date");
                        return;
                    }

                    // 3. تحضير المجلد (Directory Safety)
                    if (!Directory.Exists(Paths.IconsDir)) Directory.CreateDirectory(Paths.IconsDir);

                    // 4. المزامنة المتوازية الذكية
                    _state.SetIconSyncStatus(IconSyncStatus.Syncing);
                    var icons = remoteConfig.Icons
                        .GroupBy(x => x.FileName?.ToLowerInvariant())
                        .Select(g => g.First())
                        .ToList();

                    if (icons.Count != remoteConfig.Icons.Count)
                        _logger.LogWarning($"Manifest contained {remoteConfig.Icons.Count - icons.Count} duplicate(s). Deduplicated before sync.", context);

                    int total = icons.Count; int processedCount = 0;
                    int downloadCount = 0;
                    int failedCount = 0;

                    // تحديد سقف للملفات المتزامنة لعدم خنق الشبكة (4 ملفات في آن واحد)
                    using (var semaphore = new SemaphoreSlim(4))
                    {
                        var tasks = icons.Select(async icon =>
                        {
                            await semaphore.WaitAsync();
                            try
                            {
                                // أ. تحديث العدادات (Thread-Safe)
                                Interlocked.Increment(ref processedCount);
                                int percent = (processedCount * 100) / total;
                                scope.ReportProgress(percent, "Processing Assets", $"Item: {icon.FileName}");

                                // ب. استبعاد الأيقونات الداخلية (Office IDs)
                                if (string.IsNullOrEmpty(icon.FileName) || !icon.FileName.Contains("."))
                                    return;

                                if (icon.FileName.Trim() == ".png" || icon.FileName.Trim() == ".ico")
                                {
                                    _logger.LogWarning($"Skipping invalid filename: {icon.FileName} for control {icon.ControlName}", context);
                                    return;
                                }

                                // ج. التحقق من الحاجة للتحميل
                                string localPath = Path.Combine(Paths.IconsDir, icon.FileName);
                                bool shouldDownload = globalForce || versionMismatch || icon.ForceRefresh || !File.Exists(localPath);

                                if (shouldDownload)
                                {
                                    try
                                    {
                                        _logger.LogDebug($"Downloading: {icon.FileName} (Reason: {(globalForce ? "GlobalForce" : icon.ForceRefresh ? "ItemForce" : versionMismatch ? "NewVersion" : "MissingFile")})", context);

                                        // الاستخدام الصحيح: _http المُحقون بدلاً من HttpClient جديد
                                        var fileResponse = await _http.GetBytesAsync(Endpoints.IconsBaseUrl + icon.FileName);

                                        if (fileResponse.Success && fileResponse.Data != null && fileResponse.Data.Length > 0)
                                        {
                                            await _storage.WriteBytesAsync(localPath, fileResponse.Data).ConfigureAwait(false); Interlocked.Increment(ref downloadCount);

                                            // د. تطهير الذاكرة الداخلية وتدمير كائنات GDI+ القديمة لمنع تسريب الذاكرة
                                            if (_imageRamCache.TryRemove(GetCacheKey(icon.FileName, 16), out Image oldImg16))
                                            {
                                                oldImg16?.Dispose();
                                            }
                                            if (_imageRamCache.TryRemove(GetCacheKey(icon.FileName, 32), out Image oldImg32))
                                            {
                                                oldImg32?.Dispose();
                                            }
                                        }
                                        else
                                        {
                                            Interlocked.Increment(ref failedCount);
                                            _logger.LogWarning($"Empty or failed response for: {icon.FileName}", context);
                                        }
                                    }
                                    catch (Exception ex)
                                    {
                                        Interlocked.Increment(ref failedCount);
                                        _logger.LogWarning($"Failed to download asset: {icon.FileName}. Error: {ex.Message}", context);
                                    }
                                }
                            }
                            finally
                            {
                                semaphore.Release();
                                _state.SetIconSyncProgress(total, processedCount);
                            }
                        });

                        await Task.WhenAll(tasks);
                    }

                    // 5. التحديث النهائي (Atomic Commit)
                    _localConfig = remoteConfig;
                    string mapPath = Path.Combine(Paths.IconsDir, MapFileName);
                    await _storage.WriteTextAsync(mapPath, response.Data);

                    _state.SetIconVersion(remoteConfig.Version);
                    _state.SetIconSyncStatus(IconSyncStatus.Succeeded);

                    _logger.LogInfo($"Sync Finished. Total: {total}, New: {downloadCount}, Failed: {failedCount}", context);
                    scope.Complete($"Sync Success (v{remoteConfig.Version})");
                }
                catch (Exception ex)
                {
                    _logger.LogError("Critical Failure in Sync Pipeline", ex, context);
                    _state.SetIconSyncStatus(IconSyncStatus.Error);
                    scope.Complete("Sync failed. Check system logs.");

                    if (_state.Snapshot.Origin == AddinOrigin.UserAction)
                    {
                        DialogHelper.ShowMessage(
                            "Icon synchronization failed. Some icons might not appear correctly.",
                            "Interface Update",
                            MessageBoxIcon.Warning);
                    }

                    scope.Complete("Sync failed.");
                }
            }
        }
        /// <summary> جلب أيقونة من القرص مع حماية كاملة ضد قفل الملفات </summary>
        // إضافة هذا المتغير في أعلى الكلاس

        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, Image> _imageRamCache
            = new System.Collections.Concurrent.ConcurrentDictionary<string, Image>();

        public Image GetIcon(string fileName, bool isLarge)
        {
            string context = "IconEngine";
            if (string.IsNullOrEmpty(fileName)) return null;

            // 1. بناء مفتاح فريد للذاكرة المؤقتة (يتضمن الحجم لضمان عدم خلط الصور الكبيرة بالصغيرة)
            int targetSize = isLarge ? 32 : 16;
            string cacheKey = GetCacheKey(fileName, targetSize);

            try
            {
                // 2. محاولة جلب الصورة من الذاكرة الداخلية المتزامنة (Thread-Safe, بدون async/await)
                // السبب: GetIcon تُستدعى من خيط الـ UI مباشرة، لذا لا يمكن استخدام CacheService الـ async
                // هنا لتفادي خطر الـ Deadlock الناتج عن .GetAwaiter().GetResult()
                if (_imageRamCache.TryGetValue(cacheKey, out Image cached))
                {
                    _logger.LogDebug($"Cache Hit: [{fileName}] retrieved from RAM.", context);
                    return cached;
                }

                // 3. التحقق من وجود الملف في مجلد الأيقونات
                string path = Path.Combine(Paths.IconsDir, fileName);
                if (!File.Exists(path))
                {
                    _logger.LogWarning($"Physical Asset Missing: {fileName} at {path}", context);
                    return null;
                }

                Image processedImage = null;
                string extension = Path.GetExtension(fileName).ToLower();

                // 4. معالجة ملفات الأيقونات الحقيقية (.ico)
                if (extension == ".ico")
                {
                    using (Icon tempIcon = new Icon(path, new Size(targetSize, targetSize)))
                    {
                        // ToBitmap يحافظ على طبقة الشفافية (Alpha Channel)
                        processedImage = tempIcon.ToBitmap();
                        _logger.LogDebug($"ICO Extraction: Extracted {targetSize}px layer from {fileName}", context);
                    }
                }
                else
                {
                    // 5. معالجة الصور العادية (PNG, JPG) مع حماية ضد قفل الملفات
                    using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                    using (var ms = new MemoryStream())
                    {
                        fs.CopyTo(ms);
                        ms.Position = 0;
                        using (var rawImg = Image.FromStream(ms))
                        {
                            // استدعاء دالة التحجيم العالمية لضمان الجودة
                            processedImage = ResizeImage(rawImg, targetSize, targetSize);
                            _logger.LogDebug($"Image Scaling: Resized {fileName} to {targetSize}px with HighBicubic mode.", context);
                        }
                    }
                }

                // 6. تخزين الصورة المعالجة في الذاكرة الداخلية للاستخدام المستقبلي
                // نستخدم _imageRamCache بدلاً من CacheService لأن System.Drawing.Image
                // غير قابلة للتسلسل إلى JSON ولا يمكن حفظها على القرص
                if (processedImage != null)
                {
                    _imageRamCache[cacheKey] = processedImage;
                }

                return processedImage;
            }
            catch (Exception ex)
            {
                _logger.LogError($"Critical failure rendering {fileName}", ex, context);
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



        // ═══════════════════════════════════════════════════════════
        // ApplyAndAuditIcons — النسخة النهائية
        // 
        // بما أن MessageFilter مسجّل عالمياً في ThisAddIn_Startup:
        // - لا حاجة لـ ComRetryHelper (الفلتر يتولى إعادة المحاولة تلقائياً)
        // - نحتاج فقط try-catch حول كل زر لمنع فشل زر واحد من إيقاف الباقي
        // - إذا تجاوز الفلتر حده الزمني (3 ثوانٍ)، نلتقط الخطأ بهدوء
        // ═══════════════════════════════════════════════════════════

        public void ApplyAndAuditIcons(Microsoft.Office.Tools.Ribbon.RibbonBase ribbon)
        {
            string context = "RibbonAudit";
            _logger.LogInfo($">>> Starting Global Icon Audit for ribbon: {ribbon.GetType().Name} <<<", context);

            try
            {
                // 1. جلب الخريطة من الذاكرة
                var map = _localConfig?.Icons;
                if (map == null)
                {
                    _logger.LogWarning("Audit Aborted: No icon manifest (map) is loaded in memory.", context);
                    return;
                }

                // 2. الحصول على أزرار الريبون من الـ Cache
                var ribbonType = ribbon.GetType();
                var fields = _ribbonButtonsCache.GetOrAdd(ribbonType, type =>
                    type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                        .Where(f => typeof(RibbonButton).IsAssignableFrom(f.FieldType))
                        .ToArray());

                int foundCount = 0;
                int missingCount = 0;

                foreach (var field in fields)
                {
                    if (!typeof(RibbonButton).IsAssignableFrom(field.FieldType)) continue;

                    var button = (RibbonButton)field.GetValue(ribbon);
                    if (button == null) continue;

                    var iconEntry = map.Find(x =>
                        string.Equals(x.ControlName, field.Name, StringComparison.OrdinalIgnoreCase));

                    if (iconEntry == null)
                    {
                        _logger.LogDebug($"No configuration found for button: {field.Name}", context);
                        missingCount++;
                        continue;
                    }

                    // ══════════════════════════════════════════════════════
                    // كل زر في try-catch مستقل:
                    // - MessageFilter العالمي يتولى إعادة المحاولة تلقائياً
                    // - إذا فشل زر واحد، الباقي يستمر
                    // ══════════════════════════════════════════════════════
                    try
                    {
                        string target = iconEntry.FileName;
                        bool isInternal = !target.Contains(".");

                        if (isInternal)
                        {
                            button.Image = null;
                            button.OfficeImageId = target;
                            button.ShowImage = true;
                            button.Label = button.Label;
                            foundCount++;
                            _logger.LogDebug($"   -> Applied OfficeID: {target} to {field.Name}", context);
                        }
                        else
                        {
                            bool isLarge = button.ControlSize ==
                                Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;
                            var processedImage = GetIcon(target, isLarge);

                            if (processedImage != null)
                            {
                                button.Image = processedImage;
                                button.ShowImage = true;
                                foundCount++;
                            }
                            else
                            {
                                missingCount++;
                                _logger.LogWarning($"   -> Missing Asset File: {target} for {field.Name}", context);
                            }
                        }
                    }
                    catch (COMException comEx) when (comEx.HResult == unchecked((int)0x8001010A))
                    {
                        // MessageFilter حاول لمدة 3 ثوانٍ ولم ينجح — نتخطى هذا الزر
                        missingCount++;
                        _logger.LogWarning(
                            $"   -> Skipped {field.Name}: Excel remained busy after retry timeout.", context);
                    }
                    catch (Exception ex)
                    {
                        missingCount++;
                        _logger.LogError($"Critical failure applying icon to {field.Name}", ex, context);
                    }
                }

                // 3. حساب الأيقونات اليتيمة
                int orphanCount = 0;
                try
                {
                    if (Directory.Exists(Paths.IconsDir))
                    {
                        var filesOnDisk = Directory.GetFiles(Paths.IconsDir)
                            .Select(Path.GetFileName)
                            .Where(f => !f.Equals("icons_map.json", StringComparison.OrdinalIgnoreCase));
                        var filesInMap = map.Select(m => m.FileName).Distinct();
                        orphanCount = filesOnDisk.Count(f =>
                            !filesInMap.Contains(f, StringComparer.OrdinalIgnoreCase));
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogDebug($"Orphan calc failed: {ex.Message}", context);
                }

                _state.SetIconStats(foundCount, missingCount, orphanCount);

                // ══════════════════════════════════════════════════════
                // Invalidate محمي أيضاً — على UI Thread مع try-catch
                // لا Task.Run! COM يجب أن يبقى على UI Thread
                // ══════════════════════════════════════════════════════
                if (ribbon.RibbonUI != null)
                {
                    try
                    {
                        ribbon.RibbonUI.Invalidate();
                        _logger.LogInfo(
                            $"Ribbon Audit Complete. Found: {foundCount}, Missing: {missingCount}, Orphans: {orphanCount}",
                            context);
                    }
                    catch (COMException comEx) when (comEx.HResult == unchecked((int)0x8001010A))
                    {
                        _logger.LogWarning(
                            $"Ribbon Audit Done (Invalidate deferred — Excel busy). Found: {foundCount}, Missing: {missingCount}, Orphans: {orphanCount}",
                            context);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError("Global Audit Pipeline Crashed", ex, context);
            }
        }
        // دالة مساعدة لتحجيم الصور (حل مشكلة الـ 512x512)
        private Image ResizeImage(Image img, int width, int height)
        {
            // 1. استخدام تنسيق PixelFormat.Format32bppPArgb
            // هذا التنسيق هو الأسرع والأفضل لدعم الشفافية في ويندوز وأوفيس
            var destRect = new Rectangle(0, 0, width, height);
            var destImage = new Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);

            // 2. الحفاظ على كثافة البكسل (DPI) الأصلية للصورة لضمان عدم حدوث تشوش (Blur)
            destImage.SetResolution(img.HorizontalResolution, img.VerticalResolution);

            using (var graphics = Graphics.FromImage(destImage))
            {
                // 3. إعدادات الجودة القصوى (Ultra-Quality Settings)
                graphics.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                graphics.CompositingQuality = System.Drawing.Drawing2D.CompositingQuality.HighQuality;

                // خوارزمية Bicubic هي الأفضل لتصغير الأيقونات مع الحفاظ على حواف حادة
                graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;

                graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
                graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;

                // 4. معالجة حواف الصورة (Texture Wrap) لمنع ظهور خطوط باهتة عند الأطراف
                using (var wrapMode = new System.Drawing.Imaging.ImageAttributes())
                {
                    wrapMode.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);
                    graphics.DrawImage(img, destRect, 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, wrapMode);
                }
            }

            _logger.LogDebug($"Resize Complete: Targeted {width}x{height}", "ImageEngine");
            return destImage;
        }
        private async Task<IconConfig> LoadLocalMapAsync()
        {
            string context = "LocalManifest";
            string path = Path.Combine(Paths.IconsDir, MapFileName);

            try
            {
                // 1. التحقق من وجود الملف
                if (!File.Exists(path))
                {
                    _logger.LogDebug("Local manifest does not exist (First run or cleared).", context);
                    return null;
                }

                // 2. قراءة الملف بشكل غير متزامن بالكامل (Async I/O) لضمان عدم تجميد الأوفيس
                string json;
                using (var reader = new StreamReader(path))
                {
                    json = await reader.ReadToEndAsync();
                }

                if (string.IsNullOrWhiteSpace(json))
                {
                    _logger.LogWarning("Local manifest is empty. Deleting to trigger fresh sync.", context);
                    _storage.DeleteFile(path); // تنظيف ذاتي
                    return null;
                }

                // 3. محاولة التحويل مع معالجة أخطاء التنسيق (JSON Corruption)
                try
                {
                    var config = JsonConvert.DeserializeObject<IconConfig>(json);

                    // تحقق إضافي: هل البيانات فارغة برمجياً؟
                    if (config == null || config.Icons == null)
                    {
                        throw new JsonException("Parsed manifest resulted in a null object.");
                    }

                    _logger.LogDebug($"Manifest parsed successfully: v{config.Version} with {config.Icons.Count} definitions.", context);
                    return config;
                }
                catch (JsonException jex)
                {
                    // --- ميزة التصحيح الذاتي (Self-Healing) ---
                    _logger.LogError("Manifest file is corrupted. Wiping file to prevent persistent failures.", jex, context);
                    _storage.DeleteFile(path); // حذف الملف التالف فوراً
                    return null;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError("Critical error during local manifest discovery.", ex, context);
                return null;
            }
        }
        public void Dispose()
        {
            try
            {
                // 1. تدمير كل الصور المحجوزة في الـ RAM
                foreach (var kvp in _imageRamCache)
                {
                    kvp.Value?.Dispose();
                }

                // 2. تفريغ القاموس بالكامل
                _imageRamCache.Clear();

                _logger?.LogDebug("IconService disposed and GDI+ resources released.", SourceName);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning($"Error while disposing IconService: {ex.Message}", SourceName);
            }
        }
    }
}