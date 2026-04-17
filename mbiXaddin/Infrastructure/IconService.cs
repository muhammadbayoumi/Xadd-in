using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.Storage;
using mbiXaddin.Infrastructure.UI;
using Microsoft.Office.Core;
using Microsoft.Office.Tools.Ribbon;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Image = System.Drawing.Image;
using Svg;

namespace mbiXaddin.Features.Icons
{
    // ============================================================
    // Data Models (matching JSON structure)
    // ============================================================
    public sealed class IconConfig
    {
        [JsonProperty("Version")] public string Version { get; set; }
        [JsonProperty("Icons")] public List<IconMapItem> Icons { get; set; } = new List<IconMapItem>();
        [JsonProperty("ForceRefresh")] public bool ForceRefresh { get; set; }

        /// <summary>
        /// Extra assets to download regardless of button assignment.
        /// Used for dynamic menus, shared icons, and pre-caching.
        /// </summary>
        [JsonProperty("PreloadAssets")] public List<string> PreloadAssets { get; set; } = new List<string>();

    }


    public sealed class IconMapItem
    {
        [JsonProperty("ControlName")] public string ControlName { get; set; }
        [JsonProperty("FileName")] public string FileName { get; set; }
        [JsonProperty("ForceRefresh")] public bool ForceRefresh { get; set; }

        // الميزة الجديدة: صور مخصصة اختيارية بناءً على نص الـ Label
        [JsonProperty("StateIcons")] public Dictionary<string, string> StateIcons { get; set; }
    }

    public interface IIconService
    {
        Task InitializeAsync();
        Task SyncIconsInBackgroundAsync();
        Image GetIcon(string fileName, bool isLarge);
        Task<List<IconMapItem>> GetCurrentMapAsync();
        void ApplyAndAuditIcons(RibbonBase ribbon);
        void RefreshIconForControl(object control, string controlName);
        bool IsManifestLoaded { get; }
    }

    public sealed class IconService : IIconService, IDisposable
    {
        private const string SourceName = "IconService";
        private const string MapFileName = "icons_map.json";

        // السياقات (Contexts) الخاصة باللوج (Logging)
        private const string CtxInit = "IconInit";
        private const string CtxSync = "IconSyncEngine";
        private const string CtxEngine = "IconEngine";
        private const string CtxAudit = "RibbonAudit";
        private const string CtxManifest = "LocalManifest";

        private readonly IHttpClientService _http;
        private readonly IStorageService _storage;
        private readonly ILoggerService _logger;
        private readonly IAddinState _state;
        private readonly IStatusBarService _statusBar;

        private volatile IconConfig _localConfig;
        public bool IsManifestLoaded => _localConfig?.Icons?.Count > 0;

        // Reflection cache: stores icon-capable ribbon control fields per ribbon type
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, FieldInfo[]> _ribbonControlsCache
            = new System.Collections.Concurrent.ConcurrentDictionary<Type, FieldInfo[]>();

        // In-memory image cache (GDI+ Images are not serializable — cannot use disk-based CacheService)
        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, Image> _imageRamCache
            = new System.Collections.Concurrent.ConcurrentDictionary<string, Image>();

        // All ribbon control types that support Image/OfficeImageId/ShowImage
        private static readonly Type[] IconCapableTypes =
        {
            typeof(RibbonButton),
            typeof(RibbonSplitButton),
            typeof(RibbonToggleButton),
            typeof(RibbonMenu)
        };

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

        private string GetCacheKey(string fileName, int size) => $"UI_Icon_{fileName}_{size}";

        // ═══════════════════════════════════════════════════════════
        // Phase 1: Local asset discovery and engine initialization
        // ═══════════════════════════════════════════════════════════
        public async Task InitializeAsync()
        {
            const string context = "IconInit";
            _logger.LogInfo(">>> Phase 1: Initiating Local Asset Discovery <<<", context);

            try
            {
                _localConfig = await LoadLocalMapAsync();

                if (_localConfig?.Icons?.Count > 0)
                {
                    _state.SetIconVersion(_localConfig.Version);
                    _state.SetIconSyncStatus(IconSyncStatus.UpToDate);
                    _logger.LogInfo($"Icon Engine Ready: v{_localConfig.Version} found with {_localConfig.Icons.Count} defined assets.", context);
                }
                else
                {
                    _logger.LogWarning("Manifest Discovery: No local icons found. Engine will start in 'Standby' mode.", context);
                    _state.SetIconVersion("0.0");
                    _state.SetIconSyncStatus(IconSyncStatus.Idle);

                    if (_localConfig == null)
                        _localConfig = new IconConfig { Version = "0.0", Icons = new List<IconMapItem>() };
                }
            }
            catch (Exception ex)
            {
                _logger.LogError("Critical failure during Icon Engine initialization.", ex, context);
                _state.SetIconVersion("0.0");
                _state.SetIconSyncStatus(IconSyncStatus.Error);
            }
            finally
            {
                _logger.LogDebug("Phase 1 Complete: Asset Discovery logic finished.", context);
            }
        }

        // ═══════════════════════════════════════════════════════════
        // Phase 2: Background sync with remote server
        // ═══════════════════════════════════════════════════════════
        public async Task SyncIconsInBackgroundAsync()
        {
            const string context = "IconSyncEngine";
            _logger.LogInfo(">>> Initiating Global Icon Synchronization Pipeline <<<", context);

            using (var scope = _statusBar.BeginScope("Icon Sync"))
            {
                try
                {
                    _state.SetIconSyncStatus(IconSyncStatus.Checking);
                    scope.Update("Server", "Checking for remote updates...");

                    if (!_state.Snapshot.IsOnline)
                    {
                        _logger.LogInfo("Sync Skipped: System is offline.", context);
                        _state.SetIconSyncStatus(IsManifestLoaded ? IconSyncStatus.UpToDate : IconSyncStatus.Idle);
                        scope.Complete("Offline — using cached icons");
                        return;
                    }
                    var response = await _http.GetAsync(Endpoints.IconsMapUri.ToString());
                    if (!response.Success)
                    {
                        _logger.LogWarning("Sync Aborted: Remote manifest unreachable (Offline).", context);
                        _state.SetIconSyncStatus(IsManifestLoaded ? IconSyncStatus.UpToDate : IconSyncStatus.Error);
                        scope.Complete("Sync suspended (Offline mode)");
                        return;
                    }

                    var remoteConfig = JsonConvert.DeserializeObject<IconConfig>(response.Data);
                    if (remoteConfig?.Icons == null)
                        throw new InvalidOperationException("Incompatible or corrupted remote manifest.");

                    bool versionMismatch = _localConfig == null || remoteConfig.Version != _localConfig.Version;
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

                    _state.SetIconSyncStatus(IconSyncStatus.Syncing);

                    // Collect all asset filenames: default icons + StateIcons variants
                    var allFilesToDownload = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    var iconsToProcess = new List<IconMapItem>();

                foreach (var item in remoteConfig.Icons)
                {
                    if (!string.IsNullOrEmpty(item.FileName) && allFilesToDownload.Add(item.FileName))
                        iconsToProcess.Add(new IconMapItem { FileName = item.FileName, ForceRefresh = item.ForceRefresh });

                    if (item.StateIcons != null)
                        foreach (var stateFileName in item.StateIcons.Values)
                            if (!string.IsNullOrEmpty(stateFileName) && allFilesToDownload.Add(stateFileName))
                                iconsToProcess.Add(new IconMapItem { FileName = stateFileName, ForceRefresh = item.ForceRefresh });
                }

                // NEW: Add PreloadAssets — icons for dynamic menus, not tied to any button
                if (remoteConfig.PreloadAssets != null)
                {
                    foreach (var assetFile in remoteConfig.PreloadAssets)
                    {
                        if (!string.IsNullOrEmpty(assetFile) && allFilesToDownload.Add(assetFile))
                        {
                            iconsToProcess.Add(new IconMapItem { FileName = assetFile, ForceRefresh = remoteConfig.ForceRefresh });
                            _logger.LogDebug($"PreloadAsset queued: {assetFile}", context);
                        }
                    }

                    if (remoteConfig.PreloadAssets.Count > 0)
                        _logger.LogInfo($"PreloadAssets: {remoteConfig.PreloadAssets.Count} extra asset(s) queued for download.", context);
                }

                var icons = iconsToProcess;

                    // icons قد تكون أكبر من remoteConfig.Icons بسبب StateIcons المُضافة
                    int originalFileNames = remoteConfig.Icons
                        .Select(x => x.FileName)
                        .Where(f => !string.IsNullOrEmpty(f))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .Count();

                    int duplicatesRemoved = remoteConfig.Icons.Count - originalFileNames;

                    if (duplicatesRemoved > 0)
                        _logger.LogWarning($"Manifest contained {duplicatesRemoved} duplicate FileName(s). Deduplicated before sync.", context);

                    int stateIconsExpanded = icons.Count - originalFileNames;
                    if (stateIconsExpanded > 0)
                        _logger.LogDebug($"StateIcons expanded download list by {stateIconsExpanded} additional asset(s).", context);

                    int total = icons.Count;
                    int processedCount = 0;
                    int downloadCount = 0;
                    int failedCount = 0;

                    using (var semaphore = new SemaphoreSlim(4))
                    {
                        var tasks = icons.Select(async icon =>
                        {
                            await semaphore.WaitAsync();
                            try
                            {
                                Interlocked.Increment(ref processedCount);
                                int percent = (processedCount * 100) / total;
                                scope.ReportProgress(percent, "Processing Assets", $"Item: {icon.FileName}");

                                if (string.IsNullOrEmpty(icon.FileName) || !icon.FileName.Contains("."))
                                    return;

                                if (icon.FileName.Trim() == ".png" || icon.FileName.Trim() == ".ico")
                                {
                                    _logger.LogWarning($"Skipping invalid filename: {icon.FileName} for control {icon.ControlName}", context);
                                    return;
                                }

                                string localPath = Path.Combine(Paths.IconsDir, icon.FileName);
                                bool shouldDownload = globalForce || versionMismatch || icon.ForceRefresh || !File.Exists(localPath);

                                if (!shouldDownload) return;

                                string reason = globalForce ? "GlobalForce"
                                    : icon.ForceRefresh ? "ItemForce"
                                    : versionMismatch ? "NewVersion"
                                    : "MissingFile";

                                _logger.LogDebug($"Downloading: {icon.FileName} (Reason: {reason})", context);

                                try
                                {
                                    // Append cache-busting timestamp to force server bypass of CDN/proxy cache
                                    var fileResponse = await _http.GetBytesAsync(Endpoints.IconsBaseUrl + icon.FileName + "?t=" + DateTime.UtcNow.Ticks);

                                    if (fileResponse.Success && fileResponse.Data?.Length > 0)
                                    {
                                        // Ensure subfolder exists before writing (e.g. Icons/toolbar/)
                                        string localDir = Path.GetDirectoryName(localPath);
                                        if (!string.IsNullOrEmpty(localDir) && !Directory.Exists(localDir))
                                            Directory.CreateDirectory(localDir);

                                        await _storage.WriteBytesAsync(localPath, fileResponse.Data).ConfigureAwait(false);
                                        Interlocked.Increment(ref downloadCount);
                                        EvictCachedImages(icon.FileName);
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
                            finally
                            {
                                semaphore.Release();
                                _state.SetIconSyncProgress(total, processedCount);
                            }
                        });

                        await Task.WhenAll(tasks);
                    }

                    // Atomic commit
                    // Atomic commit — persist to disk first, then swap in-memory reference
                    string mapPath = Path.Combine(Paths.IconsDir, MapFileName);
                    await _storage.WriteTextAsync(mapPath, response.Data);

                    // Volatile write: guarantees other threads see the new reference immediately
                    _localConfig = remoteConfig;

                    _state.SetIconVersion(remoteConfig.Version);
                    _state.SetIconSyncStatus(IconSyncStatus.Succeeded);

                    _logger.LogInfo($"Sync Finished. Total: {total}, New: {downloadCount}, Failed: {failedCount}", context);
                    scope.Complete($"Sync Success (v{remoteConfig.Version})");
                }
                catch (Exception ex)
                {
                    _logger.LogError("Critical Failure in Sync Pipeline", ex, context);
                    _state.SetIconSyncStatus(IconSyncStatus.Error);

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

        // ═══════════════════════════════════════════════════════════
        // Icon retrieval with file-lock protection
        // ═══════════════════════════════════════════════════════════
        public Image GetIcon(string fileName, bool isLarge)
        {
            const string context = "IconEngine";
            if (string.IsNullOrEmpty(fileName)) return null;

            // SVG needs minimum 32px — outline icons are unreadable at 16px
            string ext = Path.GetExtension(fileName).ToLowerInvariant();
            int targetSize = (isLarge || ext == ".svg") ? 32 : 16;
            string cacheKey = GetCacheKey(fileName, targetSize);

            try
            {
                if (_imageRamCache.TryGetValue(cacheKey, out Image cached))
                {
                    _logger.LogDebug($"Cache Hit: [{fileName}] retrieved from RAM.", context);
                    return cached;
                }

                // Normalize separators to support subfolder paths like "toolbar/icon.png"
                // Search recursively — no need to specify subfolder in JSON
                string path = FindIconPath(fileName);
                if (path == null)
                {
                    _logger.LogWarning($"Physical Asset Missing: {fileName} (searched all subfolders)", context);
                    return null;
                }


                Image processedImage;
                string extension = Path.GetExtension(fileName).ToLowerInvariant();

                switch (extension)
                {
                    case ".ico":
                        using (var tempIcon = new Icon(path, new Size(targetSize, targetSize)))
                        {
                            processedImage = tempIcon.ToBitmap();
                            _logger.LogDebug($"ICO Extraction: Extracted {targetSize}px layer from {fileName}", context);
                        }
                        break;

                    case ".svg":
                        processedImage = RenderSvg(path, targetSize);
                        if (processedImage == null)
                        {
                            _logger.LogWarning($"SVG render failed: {fileName}", context);
                            return null;
                        }
                        _logger.LogDebug($"SVG Render: Rendered {fileName} to {targetSize}px.", context);
                        break;

                    default: // .png, .jpg, .bmp, .gif
                        byte[] fileBytes = _storage.ReadBytes(path);
                        if (fileBytes == null || fileBytes.Length == 0) return null;

                        using (var ms = new MemoryStream(fileBytes))
                        using (var rawImg = Image.FromStream(ms))
                        {
                            processedImage = ResizeImage(rawImg, targetSize, targetSize);
                            _logger.LogDebug($"Image Scaling: Resized {fileName} to {targetSize}px with HighBicubic mode.", context);
                        }
                        break;
                }

                if (processedImage != null)
                {
                    // If another thread cached the same key first, discard our copy and return theirs
                    var cachedImage = _imageRamCache.GetOrAdd(cacheKey, processedImage);
                    if (!ReferenceEquals(cachedImage, processedImage))
                        processedImage.Dispose();
                    return cachedImage;
                }

                return null;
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
                _localConfig = await LoadLocalMapAsync();
            }
            return _localConfig?.Icons ?? new List<IconMapItem>();
        }

        // ═══════════════════════════════════════════════════════════
        // ApplyAndAuditIcons — supports all icon-capable ribbon types
        //
        // MessageFilter is registered globally in ThisAddIn_Startup:
        // - No need for ComRetryHelper (filter handles retries)
        // - Each control wrapped in try-catch for fault isolation
        // ═══════════════════════════════════════════════════════════
        public void ApplyAndAuditIcons(RibbonBase ribbon)
        {
            const string context = "RibbonAudit";
            _logger.LogInfo($">>> Starting Global Icon Audit for ribbon: {ribbon.GetType().Name} <<<", context);

            try
            {
                var map = _localConfig?.Icons;
                if (map == null)
                {
                    _logger.LogWarning("Audit Aborted: No icon manifest (map) is loaded in memory.", context);
                    return;
                }

                // Get all icon-capable fields (cached per ribbon type)
                var ribbonType = ribbon.GetType();
                var fields = _ribbonControlsCache.GetOrAdd(ribbonType, type =>
                    type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                        .Where(f => IconCapableTypes.Any(t => t.IsAssignableFrom(f.FieldType)))
                        .ToArray());

                int foundCount = 0;
                int missingCount = 0;

                foreach (var field in fields)
                {
                    var control = field.GetValue(ribbon);
                    if (control == null) continue;

                    var iconEntry = map.Find(x =>
                        string.Equals(x.ControlName, field.Name, StringComparison.OrdinalIgnoreCase));

                    if (iconEntry == null)
                    {
                        _logger.LogDebug($"No configuration found for control: {field.Name}", context);
                        missingCount++;
                        continue;
                    }

                    try
                    {
                        bool applied = ApplyIconToControl(control, iconEntry, field.Name, context);
                        if (applied)
                            foundCount++;
                        else
                            missingCount++;
                    }
                    catch (COMException comEx) when (comEx.HResult == unchecked((int)0x8001010A))
                    {
                        missingCount++;
                        _logger.LogWarning($"   -> Skipped {field.Name}: Excel remained busy after retry timeout.", context);
                    }
                    catch (Exception ex)
                    {
                        missingCount++;
                        _logger.LogError($"Critical failure applying icon to {field.Name}", ex, context);
                    }
                }

                int orphanCount = CountOrphanFiles(map, context);
                _state.SetIconStats(foundCount, missingCount, orphanCount);

                InvalidateRibbon(ribbon, foundCount, missingCount, orphanCount, context);
            }
            catch (Exception ex)
            {
                _logger.LogError("Global Audit Pipeline Crashed", ex, context);
            }
        }

        // ═══════════════════════════════════════════════════════════
        // Private Helpers
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// Applies icon to any supported ribbon control type.
        /// Returns true if icon was applied successfully.
        /// </summary>
        private bool ApplyIconToControl(object control, IconMapItem iconEntry, string fieldName, string context)
        {
            // 1. الصورة الافتراضية للزر
            string target = iconEntry.FileName;
            // 2. الميزة الجديدة: محاولة قراءة نص الـ Label للزر الحالي
            string currentLabel = GetControlLabel(control);
            // 3. إذا كان الزر يمتلك Label، ويوجد في الـ JSON إعدادات StateIcons لهذا الـ Label
            if (!string.IsNullOrEmpty(currentLabel) &&
                iconEntry.StateIcons != null &&
                iconEntry.StateIcons.TryGetValue(currentLabel, out string stateIconFileName))
            {
                target = stateIconFileName; // استبدال الصورة الافتراضية بصورة الحالة
                _logger.LogDebug($"   -> Label Match Found: Using {target} for label '{currentLabel}'", context);
            }

            if (string.IsNullOrEmpty(target)) return false; // حماية إضافية

            bool isInternal = !target.Contains(".");

            if (isInternal)
            {
                SetControlIcon(control, officeImageId: target);
                _logger.LogDebug($"   -> Applied OfficeID: {target} to {fieldName}", context);
                return true;
            }

            bool isLarge = GetControlSize(control) == RibbonControlSize.RibbonControlSizeLarge;
            var processedImage = GetIcon(target, isLarge);

            if (processedImage != null)
            {
                SetControlIcon(control, image: processedImage);
                return true;
            }

            _logger.LogWarning($"   -> Missing Asset File: {target} for {fieldName}", context);
            return false;
        }

        /// <summary>
        /// Sets Image/OfficeImageId/ShowImage on any supported ribbon control type.
        /// </summary>
        private static void SetControlIcon(object control, Image image = null, string officeImageId = null)
        {
            switch (control)
            {
                case RibbonButton btn:
                    btn.Image = image;
                    if (officeImageId != null) btn.OfficeImageId = officeImageId;
                    btn.ShowImage = true;
                    break;

                case RibbonSplitButton split:
                    split.Image = image;
                    if (officeImageId != null) split.OfficeImageId = officeImageId;
                    break;

                case RibbonToggleButton toggle:
                    toggle.Image = image;
                    if (officeImageId != null) toggle.OfficeImageId = officeImageId;
                    toggle.ShowImage = true;
                    break;

                case RibbonMenu menu:
                    menu.Image = image;
                    if (officeImageId != null) menu.OfficeImageId = officeImageId;
                    break;
            }
        }

        /// <summary>
        /// Reads ControlSize from any supported ribbon control type.
        /// </summary>
        private static RibbonControlSize GetControlSize(object control)
        {
            switch (control)
            {
                case RibbonButton btn: return btn.ControlSize;
                case RibbonSplitButton split: return split.ControlSize;
                case RibbonToggleButton toggle: return toggle.ControlSize;
                case RibbonMenu menu: return menu.ControlSize;
                default: return RibbonControlSize.RibbonControlSizeRegular;
            }
        }

        /// <summary>
        /// Evicts all cached image sizes for a given filename after a fresh download.
        /// </summary>
        private void EvictCachedImages(string fileName)
        {
            // Evict image RAM cache
            int[] sizes = { 16, 32 };
            foreach (int size in sizes)
            {
                if (_imageRamCache.TryRemove(GetCacheKey(fileName, size), out Image old))
                    old?.Dispose();
            }

            // Evict path cache — file may have moved to a different subfolder
            _pathCache.TryRemove(fileName, out _);
        }


        /// <summary>
        /// Counts icon files on disk that are not referenced in the manifest.
        /// </summary>
        private int CountOrphanFiles(List<IconMapItem> map, string context)
        {
            try
            {
                if (!Directory.Exists(Paths.IconsDir)) return 0;

                // Recursive search — covers all subfolders under IconsDir
                var filesOnDisk = Directory.GetFiles(Paths.IconsDir, "*", SearchOption.AllDirectories)
                    .Select(f => f.Substring(Paths.IconsDir.Length)
                                  .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                                  .Replace(Path.DirectorySeparatorChar, '/'))   // normalize to forward-slash for comparison
                    .Where(f => !f.Equals(MapFileName, StringComparison.OrdinalIgnoreCase));

                // Normalize map filenames to forward-slash as well
                var filesInMap = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var item in map)
                {
                    if (!string.IsNullOrEmpty(item.FileName))
                        filesInMap.Add(item.FileName.Replace('\\', '/'));

                    if (item.StateIcons != null)
                        foreach (var stateFile in item.StateIcons.Values)
                            if (!string.IsNullOrEmpty(stateFile))
                                filesInMap.Add(stateFile.Replace('\\', '/'));
                }

                return filesOnDisk.Count(f => !filesInMap.Contains(f));

            }
            catch (Exception ex)
            {
                _logger.LogDebug($"Orphan calc failed: {ex.Message}", context);
                return 0;
            }
        }

        /// <summary>
        /// Safely invalidates the ribbon UI (must run on UI thread).
        /// </summary>
        private void InvalidateRibbon(RibbonBase ribbon, int found, int missing, int orphans, string context)
        {
            if (ribbon.RibbonUI == null) return;

            try
            {
                ribbon.RibbonUI.Invalidate();
                _logger.LogInfo($"Ribbon Audit Complete. Found: {found}, Missing: {missing}, Orphans: {orphans}", context);
            }
            catch (COMException comEx) when (comEx.HResult == unchecked((int)0x8001010A))
            {
                _logger.LogWarning($"Ribbon Audit Done (Invalidate deferred — Excel busy). Found: {found}, Missing: {missing}, Orphans: {orphans}", context);
            }
        }

        /// <summary>
        /// High-quality image resizer with transparency support.
        /// </summary>
        private Image ResizeImage(Image img, int width, int height)
        {
            var destRect = new Rectangle(0, 0, width, height);
            var destImage = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
            destImage.SetResolution(img.HorizontalResolution, img.VerticalResolution);

            using (var graphics = Graphics.FromImage(destImage))
            {
                // التعديل هنا لتحسين جودة الحواف الشفافة في الـ PNG
                graphics.CompositingMode = CompositingMode.SourceOver;
                graphics.Clear(Color.Transparent);

                graphics.CompositingQuality = CompositingQuality.HighQuality;
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.SmoothingMode = SmoothingMode.HighQuality;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;

                using (var wrapMode = new ImageAttributes())
                {
                    wrapMode.SetWrapMode(WrapMode.TileFlipXY);
                    graphics.DrawImage(img, destRect, 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, wrapMode);
                }
            }

            _logger.LogDebug($"Resize Complete: Targeted {width}x{height}", "ImageEngine");
            return destImage;
        }

        /// <summary>
        /// Renders an SVG file to a Bitmap using Supersampling for highest quality at small sizes.
        /// Handles: currentColor replacement, stroke thickening, viewBox normalization.
        /// </summary>
        private Image RenderSvg(string path, int targetSize)
        {
            try
            {
                string svgText = File.ReadAllText(path);

                // Fix currentColor (CSS value unsupported by Svg.NET)
                svgText = svgText.Replace("currentColor", "#000000");

                // Thicken strokes for small sizes — thin lines vanish at 16-32px
                if (targetSize <= 32)
                {
                    svgText = System.Text.RegularExpressions.Regex.Replace(
                        svgText,
                        @"stroke-width=""([0-9.]+)""",
                        m =>
                        {
                            if (!double.TryParse(m.Groups[1].Value,
                                System.Globalization.NumberStyles.Any,
                                System.Globalization.CultureInfo.InvariantCulture, out double w))
                                return m.Value;

                            double newW = targetSize <= 16 ? Math.Max(w, 2.5) : Math.Max(w, 1.8);
                            return $"stroke-width=\"{newW.ToString(System.Globalization.CultureInfo.InvariantCulture)}\"";
                        });
                }

                SvgDocument svgDoc;
                using (var ms = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(svgText)))
                {
                    svgDoc = SvgDocument.Open<SvgDocument>(ms);
                }

                if (svgDoc == null) return null;

                // Ensure viewBox for proper scaling
                if (svgDoc.ViewBox.Equals(SvgViewBox.Empty))
                {
                    if (svgDoc.Width.Value > 0 && svgDoc.Height.Value > 0)
                        svgDoc.ViewBox = new SvgViewBox(0, 0, svgDoc.Width.Value, svgDoc.Height.Value);
                    else
                        svgDoc.ViewBox = new SvgViewBox(0, 0, 24, 24);
                }

                // Render at 4x then downscale (Supersampling anti-aliasing)
                int renderSize = targetSize * 4;
                svgDoc.Width = new SvgUnit(SvgUnitType.Pixel, renderSize);
                svgDoc.Height = new SvgUnit(SvgUnitType.Pixel, renderSize);

                using (var largeBitmap = svgDoc.Draw(renderSize, renderSize))
                {
                    if (largeBitmap == null) return null;

                    var final = new Bitmap(targetSize, targetSize, PixelFormat.Format32bppPArgb);
                    final.SetResolution(96, 96);

                    using (var g = Graphics.FromImage(final))
                    {
                        g.CompositingMode = CompositingMode.SourceOver;
                        g.CompositingQuality = CompositingQuality.HighQuality;
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.SmoothingMode = SmoothingMode.HighQuality;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.Clear(Color.Transparent);

                        // TileFlipXY wrap mode prevents edge-bleeding artifacts during downscale
                        using (var wrapMode = new System.Drawing.Imaging.ImageAttributes())
                        {
                            wrapMode.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);

                            var destRect = new Rectangle(0, 0, targetSize, targetSize);
                            g.DrawImage(largeBitmap, destRect, 0, 0, largeBitmap.Width, largeBitmap.Height, GraphicsUnit.Pixel, wrapMode);
                        }
                    }
                    _logger?.LogDebug($"SVG Render: {Path.GetFileName(path)} → {renderSize}px → {targetSize}px (4x supersample)", "IconEngine");
                    return final;
                 }
            }
            catch (Exception ex)
            {
                _logger?.LogWarning($"SVG render error for {Path.GetFileName(path)}: {ex.Message}", "IconEngine");
                return null;
            }
        }

        /// <summary>
        /// Loads icon manifest from local storage with self-healing on corruption.
        /// </summary>
        private async Task<IconConfig> LoadLocalMapAsync()
        {
            const string context = "LocalManifest";
            string path = Path.Combine(Paths.IconsDir, MapFileName);

            try
            {
                if (!_storage.FileExists(path))
                {
                    _logger.LogDebug("Local manifest does not exist (First run or cleared).", context);
                    return null;
                }

                // استخدام _storage بدلاً من القراءة المباشرة للاستفادة من Retry Policy
                string json = await _storage.ReadTextAsync(path);

                if (string.IsNullOrWhiteSpace(json))
                {
                    _logger.LogWarning("Local manifest is empty. Deleting to trigger fresh sync.", context);
                    _storage.DeleteFile(path);
                    return null;
                }

                try
                {
                    var config = JsonConvert.DeserializeObject<IconConfig>(json);

                    if (config?.Icons == null)
                        throw new JsonException("Parsed manifest resulted in a null object.");

                    _logger.LogDebug($"Manifest parsed successfully: v{config.Version} with {config.Icons.Count} definitions.", context);
                    return config;
                }
                catch (JsonException jex)
                {
                    _logger.LogError("Manifest file is corrupted. Wiping file to prevent persistent failures.", jex, context);
                    _storage.DeleteFile(path);
                    return null;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError("Critical error during local manifest discovery.", ex, context);
                return null;
            }
        }

        /// <summary>
        /// Reads Label from any supported ribbon control type safely.
        /// </summary>
        private static string GetControlLabel(object control)
        {
            switch (control)
            {
                case RibbonButton btn: return btn.Label;
                case RibbonSplitButton split: return split.Label;
                case RibbonToggleButton toggle: return toggle.Label;
                case RibbonMenu menu: return menu.Label;
                default: return null;
            }
        }
        public void RefreshIconForControl(object control, string controlName)
        {
            var map = _localConfig?.Icons;
            if (map == null || control == null || string.IsNullOrEmpty(controlName)) return;

            var iconEntry = map.Find(x => string.Equals(x.ControlName, controlName, StringComparison.OrdinalIgnoreCase));

            if (iconEntry != null)
            {
                try
                {
                    // 1. تطبيق الصورة على الزر
                    ApplyIconToControl(control, iconEntry, controlName, "DirectRefresh");

                    // 2. إجبار الريبون على التحديث (هنا تكمن الخطورة، وهنا نضع الدرع!)
                    if (control is RibbonControl ribbonCtrl && ribbonCtrl.Ribbon != null)
                    {
                        ribbonCtrl.Ribbon.RibbonUI?.InvalidateControl(controlName);
                    }
                }
                catch (COMException comEx) when (comEx.HResult == unchecked((int)0x8001010A))
                {
                    // تم امتصاص الصدمة بنجاح: الإكسيل مشغول الآن، سنتجاهل التحديث لتجنب الانهيار
                    _logger.LogDebug($"Deferred icon update for {controlName} — Excel is busy.", "IconEngine");
                }
                catch (Exception ex)
                {
                    _logger.LogError($"Failed to refresh icon for {controlName}.", ex, "IconEngine");
                }
            }
        }
        /// <summary>
        /// Searches for an icon file by name across all subfolders under IconsDir.
        /// Returns the full path if found, null otherwise.
        /// Caches results to avoid repeated disk scans.
        /// </summary>
        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> _pathCache
            = new System.Collections.Concurrent.ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private string FindIconPath(string fileName)
        {
            // Check path cache first
            if (_pathCache.TryGetValue(fileName, out string cachedPath))
                return File.Exists(cachedPath) ? cachedPath : null;

            if (!Directory.Exists(Paths.IconsDir)) return null;

            var found = Directory.GetFiles(Paths.IconsDir, fileName, SearchOption.AllDirectories)
                                 .FirstOrDefault();

            if (found != null)
                _pathCache[fileName] = found;

            return found;
        }
        public void Dispose()
        {
            try
            {
                foreach (var kvp in _imageRamCache)
                    kvp.Value?.Dispose();

                _imageRamCache.Clear();
                _pathCache.Clear();  // ← NEW

                _localConfig = null;  // ← release JSON memory

                _logger?.LogDebug("IconService disposed and GDI+ resources released.", SourceName);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning($"Error while disposing IconService: {ex.Message}", SourceName);
            }
        }
    }
}
