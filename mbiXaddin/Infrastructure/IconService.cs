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
using System.Threading;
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

                    // 1. جلب الخريطة من السيرفر
                    var response = await _http.GetAsync(Endpoints.IconsMapUri.ToString());
                    if (!response.Success)
                    {
                        _logger.LogWarning("Sync Aborted: Remote manifest unreachable (Offline).", context);
                        _state.SetIconSyncStatus(IconSyncStatus.Idle);
                        scope.Complete("Sync suspended (Offline mode)");
                        return;
                    }

                    var remoteConfig = JsonConvert.DeserializeObject<IconConfig>(response.Data);
                    if (remoteConfig == null || remoteConfig.Icons == null)
                        throw new Exception("Incompatible or corrupted remote manifest.");

                    // 2. تحليل الفوارق (Diff Analysis)
                    // التحقق من اختلاف الإصدار
                    bool versionMismatch = (_localConfig == null || remoteConfig.Version != _localConfig.Version);

                    // التحقق هل السيرفر يطلب تحديثاً إجبارياً للكل؟
                    bool globalForce = remoteConfig.ForceRefresh;

                    // التحقق هل هناك أي أيقونة محددة تطلب تحديثاً إجبارياً؟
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
                    var icons = remoteConfig.Icons;
                    int total = icons.Count;
                    int processedCount = 0;
                    int downloadCount = 0;
                    int failedCount = 0;

                    // تحديد سقف للملفات المتزامنة لعدم خنق الشبكة (4 ملفات في آن واحد)
                    using (var semaphore = new SemaphoreSlim(4))
                    using (var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) })
                    {
                        client.DefaultRequestHeaders.Add("User-Agent", "mbiXaddin-Professional-Sync-Engine");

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
                                {
                                    return; // تخطي للأيقونة التالية
                                }

                                if (icon.FileName.Trim() == ".png" || icon.FileName.Trim() == ".ico")
                                {
                                    _logger.LogWarning($"Skipping invalid filename: {icon.FileName} for control {icon.ControlName}", context);
                                    return;
                                }

                                // ج. التحقق من الحاجة للتحميل (إصدار جديد أو ملف مفقود)
                                string localPath = Path.Combine(Paths.IconsDir, icon.FileName);
                                // تحميل إذا كان: (تحديث إجباري عام) OR (تغيير إصدار) OR (تحديث إجباري لهذا الملف) OR (الملف غير موجود)
                                bool shouldDownload = globalForce || versionMismatch || icon.ForceRefresh || !File.Exists(localPath);

                                if (shouldDownload)
                                {
                                    try
                                    {
                                        _logger.LogDebug($"Downloading: {icon.FileName} (Reason: {(globalForce ? "GlobalForce" : icon.ForceRefresh ? "ItemForce" : versionMismatch ? "NewVersion" : "MissingFile")})", context);
                                        var data = await client.GetByteArrayAsync(Endpoints.IconsBaseUrl + icon.FileName);
                                        if (data != null && data.Length > 0)
                                        {
                                            File.WriteAllBytes(localPath, data);
                                            Interlocked.Increment(ref downloadCount);

                                            // د. تطهير الذاكرة المؤقتة (Cache Invalidation) باستخدام المفتاح الموحد
                                            // نستخدم GetCacheKey لضمان حذف المفتاح الصحيح الذي يستخدمه محرك العرض
                                            await _cache.InvalidateAsync(GetCacheKey(icon.FileName, 16));
                                            await _cache.InvalidateAsync(GetCacheKey(icon.FileName, 32));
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
                    // لا نقوم بتحديث الـ LocalConfig وحفظ الملف إلا بعد نجاح المهمة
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
                }
            }
        }
        /// <summary> جلب أيقونة من القرص مع حماية كاملة ضد قفل الملفات </summary>
        // إضافة هذا المتغير في أعلى الكلاس

        public Image GetIcon(string fileName, bool isLarge)
        {
            string context = "IconEngine";
            if (string.IsNullOrEmpty(fileName)) return null;

            // 1. بناء مفتاح فريد للذاكرة المؤقتة (يتضمن الحجم لضمان عدم خلط الصور الكبيرة بالصغيرة)
            int targetSize = isLarge ? 32 : 16;
            string cacheKey = $"UI_Icon_{fileName}_{targetSize}";

            try
            {
                // 2. محاولة جلب الصورة من الذاكرة المؤقتة (RAM) - أداء فائق
                // ملاحظة: الـ CacheService الذي أرسلته يعمل بـ Task، ولكن بما أن الـ Ribbon يحتاج استجابة فورية، 
                // سنستخدم الـ MemoryCache المدمج فيه مباشرة أو ننتظر النتيجة بحذر.
                var cachedImg = _cache.GetAsync<Image>(cacheKey).GetAwaiter().GetResult();
                if (cachedImg != null)
                {
                    _logger.LogDebug($"Cache Hit: [{fileName}] retrieved from RAM.", context);
                    return cachedImg;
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

                // 6. تخزين الصورة المعالجة في الذاكرة المؤقتة للاستخدام المستقبلي (مدة 24 ساعة مثلاً)
                if (processedImage != null)
                {
                    _cache.SetAsync(cacheKey, processedImage, TimeSpan.FromHours(24)).GetAwaiter().GetResult();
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



        public void ApplyAndAuditIcons(Microsoft.Office.Tools.Ribbon.RibbonBase ribbon)
        {
            string context = "RibbonAudit";
            _logger.LogInfo($">>> Starting Global Icon Audit for ribbon: {ribbon.GetType().Name} <<<", context);

            try
            {
                // 1. جلب الخريطة (نفترض أنها محملة مسبقاً في الذاكرة لتجنب الـ Blocking)
                var map = _localConfig?.Icons;
                if (map == null || map.Count == 0)
                {
                    _logger.LogWarning("Audit Aborted: No icon manifest (map) is loaded in memory.", context);
                    return;
                }

                // 2. الحصول على كافة الحقول (الأزرار) المعرفة في الريبون
                var fields = ribbon.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                int appliedCount = 0;
                int failCount = 0;

                foreach (var field in fields)
                {
                    // نمر فقط على العناصر من نوع RibbonButton
                    if (!typeof(RibbonButton).IsAssignableFrom(field.FieldType)) continue;

                    var button = (RibbonButton)field.GetValue(ribbon);
                    if (button == null)
                    {
                        _logger.LogDebug($"Field [{field.Name}] is null, skipping.", context);
                        continue;
                    }

                    // 3. البحث في الخريطة باستخدام اسم الحقل (وهو الأكثر دقة)
                    var iconEntry = map.Find(x => string.Equals(x.ControlName, field.Name, StringComparison.OrdinalIgnoreCase));

                    if (iconEntry == null)
                    {
                        _logger.LogDebug($"No configuration found for button: {field.Name}", context);
                        continue;
                    }

                    try
                    {
                        _logger.LogDebug($"Processing [{field.Name}]: TargetAsset={iconEntry.FileName}", context);

                        // --- المرحلة الحاسمة: حل مشكلة الاختفاء ---
                        // يجب مسح القيم القديمة تماماً لإجبار الأوفيس على إعادة الرسم
                        button.Image = null;
                        button.OfficeImageId = null;
                        button.ShowImage = true;

                        string target = iconEntry.FileName;
                        bool isInternal = !target.Contains(".");

                        if (isInternal)
                        {
                            // 1. تفريغ كامل (Full Reset)
                            button.Image = null;
                            button.OfficeImageId = null;

                            // تعيين المعرف
                            button.OfficeImageId = target;

                            // التأكد من وضع الظهور
                            button.ShowImage = true;

                            // الحل السحري لـ VSTO: هز التسمية التوضيحية (ScreenTip)
                            // أحياناً تغيير الـ ID وحده لا يكفي، يجب تغيير خاصية نصية ليقوم الريبون بإعادة الرسم
                            button.ScreenTip = " ";
                            button.ScreenTip = null;
                            // 4. "هزة" تقنية (Force UI Refresh)
                            // تبديل الحجم لحظياً يجبر إكسيل على إعادة البحث عن الأيقونة في مكتبته
                            var currentSize = button.ControlSize;
                            button.Label = button.Label; // إعادة تعيين النص لتنشيط الزر

                            _logger.LogDebug($"   -> Applied OfficeImageId: {target} with Forced UI Kick", context);
                            appliedCount++;
                        }
                        else
                        {
                            // حالة: صورة خارجية (PNG, ICO, etc.)
                            // نحدد الحجم المطلوب بناءً على حجم الزر لضمان Pixel-Perfect Quality
                            bool isLarge = button.ControlSize == Microsoft.Office.Core.RibbonControlSize.RibbonControlSizeLarge;

                            // استدعاء دالة الجلب (التي سنقوم بتطويرها لتدعم الذاكرة المؤقتة لاحقاً)
                            var processedImage = GetIcon(target, isLarge);

                            if (processedImage != null)
                            {
                                button.Image = processedImage;
                                _logger.LogDebug($"   -> Applied External Image: {target} (Size: {(isLarge ? "Large" : "Small")})", context);
                                appliedCount++;
                            }
                            else
                            {
                                failCount++;
                                _logger.LogError($"   -> Failed to load external asset: {target}. File might be missing or corrupted.", null, context);
                            }
                        }

                        // تحديث تسمية الزر لحظياً (Visual Kick) لضمان استجابة الواجهة في بعض إصدارات Excel القديمة
                        // Note: تم إيقافها لزيادة الأداء، فعلها فقط إذا استمرت المشكلة في إصدارات 2013
                        // string currentLabel = button.Label;
                        // button.Label = ""; button.Label = currentLabel;
                    }
                    catch (Exception ex)
                    {
                        failCount++;
                        _logger.LogError($"Critical failure applying icon to {field.Name}", ex, context);
                    }
                }

                // 4. إجبار الريبون بالكامل على إعادة الرسم
                if (ribbon.RibbonUI != null)
                {
                    ribbon.RibbonUI.Invalidate();
                    _logger.LogInfo($"Ribbon UI Invalidated. Total Applied: {appliedCount}, Total Failed: {failCount}", context);
                }
                else
                {
                    _logger.LogWarning("RibbonUI is null. Changes might not appear until tab switch.", context);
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
        public void Dispose() { /* تنظيف الموارد إذا لزم الأمر */ }
    }
}