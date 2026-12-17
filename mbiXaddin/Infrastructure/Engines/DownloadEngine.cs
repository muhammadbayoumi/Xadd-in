/* ========================================================================================================
 * FILE: DownloadEngine.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * Downloads files/sheets from URLs with two storage strategies:
 *
 *   CACHED MODE (default):
 *     First call  → downloads from URL → saves to Paths.SheetsDir → opens from disk
 *     Next calls  → serves from disk instantly (no network needed)
 *     Force refresh → re-downloads even if file exists
 *
 *   STREAM MODE:
 *     Every call  → downloads from URL → opens directly from memory
 *     No files saved to disk — nothing persists after Excel closes
 *
 * USAGE:
 *   // Download and open as Excel sheet (cached)
 *   await _downloadEngine.DownloadAndOpenAsync("SHEET_001", DownloadMode.Cached);
 *
 *   // Download and open as Excel sheet (always fresh)
 *   await _downloadEngine.DownloadAndOpenAsync("SHEET_001", DownloadMode.Stream);
 *
 *   // Download to disk only (no Excel open)
 *   string path = await _downloadEngine.DownloadToFileAsync("SHEET_001");
 *
 *   // Get raw bytes (for custom processing)
 *   byte[] data = await _downloadEngine.DownloadBytesAsync("SHEET_001");
 *
 *   // Check if cached locally
 *   bool exists = _downloadEngine.IsCached("SHEET_001");
 *
 *   // Clear cached file
 *   _downloadEngine.ClearCache("SHEET_001");
 *
 * DATA SOURCE:
 *   Reads SheetKey → DownloadURL mapping from SQLite table (configurable).
 *   Default table: MBI_Sheet_Library
 *
 * DI REGISTRATION:
 *   services.AddSingleton<DownloadEngine>();
 *
 * ARCHITECTURE:
 *   Section 1: Public API          — DownloadAndOpenAsync, DownloadToFileAsync, DownloadBytesAsync
 *   Section 2: Core Pipeline       — Resolve URL, Download, Save, Open
 *   Section 3: Cache Management    — IsCached, ClearCache, ClearAll, GetCachePath
 *   Section 4: Excel Integration   — OpenInExcel (from file or bytes)
 *   Section 5: Helpers             — SanitizeFileName, ResolveUrl
 * ======================================================================================================== */

using mbiXaddin.Core;
using mbiXaddin.Core.Utils;
using mbiXaddin.Infrastructure.Database;
using mbiXaddin.Core.Logging;
using mbiXaddin.Infrastructure.Network;
using mbiXaddin.Infrastructure.UI;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Excel = Microsoft.Office.Interop.Excel;

namespace mbiXaddin.Infrastructure.Engines
{
    // ════════════════════════════════════════════════════════════
    // ENUMS
    // ════════════════════════════════════════════════════════════

    /// <summary>
    /// How downloaded files are stored.
    /// </summary>
    public enum DownloadMode
    {
        /// <summary>
        /// Download once → save to Paths.SheetsDir → serve from disk next time.
        /// Best for: large files, slow connections, offline access.
        /// </summary>
        Cached,

        /// <summary>
        /// Always download fresh → open from memory → nothing saved to disk.
        /// Best for: frequently changing files, sensitive data, temp previews.
        /// </summary>
        Stream
    }

    // ════════════════════════════════════════════════════════════
    // RESULT
    // ════════════════════════════════════════════════════════════

    /// <summary>
    /// Result of a download operation.
    /// </summary>
    public sealed class DownloadResult
    {
        public bool Success { get; set; }
        public string SheetKey { get; set; }
        public string FilePath { get; set; }
        public string SheetName { get; set; }
        public string ErrorMessage { get; set; }
        public long BytesDownloaded { get; set; }
        public bool FromCache { get; set; }
        public TimeSpan Duration { get; set; }

        public static DownloadResult Ok(string key, string path, string name, long bytes, bool fromCache, TimeSpan dur)
            => new DownloadResult { Success = true, SheetKey = key, FilePath = path, SheetName = name, BytesDownloaded = bytes, FromCache = fromCache, Duration = dur };

        public static DownloadResult Fail(string key, string error)
            => new DownloadResult { Success = false, SheetKey = key, ErrorMessage = error };

        public override string ToString()
            => Success
                ? $"[OK] {SheetKey} → {(FromCache ? "cache" : "downloaded")} ({BytesDownloaded / 1024}KB, {Duration.TotalSeconds:F1}s)"
                : $"[FAIL] {SheetKey} → {ErrorMessage}";
    }

    // ════════════════════════════════════════════════════════════
    // DOWNLOAD CONFIG
    // ════════════════════════════════════════════════════════════

    /// <summary>
    /// Configures which SQLite table and columns to use for URL resolution.
    /// </summary>
    public sealed class DownloadSourceConfig
    {
        /// <summary>SQLite table containing sheet definitions.</summary>
        public string TableName { get; set; } = "mbiXaddin_sheet_library";

        /// <summary>Column containing the unique key.</summary>
        public string KeyColumn { get; set; } = "SheetKey";

        /// <summary>Column containing the download URL.</summary>
        public string UrlColumn { get; set; } = "DownloadURL";

        /// <summary>Column containing the display name.</summary>
        public string NameColumn { get; set; } = "SheetName";

        /// <summary>
        /// Optional column holding the file format/type (e.g. "PDF", "XLSX"). When set, the saved file's
        /// extension is taken from here — authoritative for the file type, unlike a name/URL that may hide
        /// or omit the extension (e.g. Google Drive "uc?export=download" links).
        /// </summary>
        public string FormatColumn { get; set; }

        /// <summary>
        /// When true, the URL from <see cref="UrlColumn"/> is treated as a Google Drive share/view link and
        /// converted to a direct-download URL before fetching (role MENU_DRIVE_URL). Default false = the URL
        /// is already a direct link (role MENU_URL).
        /// </summary>
        public bool ConvertDriveUrl { get; set; }

        /// <summary>Base directory for saved files. Null = Paths.SheetsDir (downloaded spreadsheets);
        /// document libraries set Paths.LibraryDir so their files live under an accurately-named root.</summary>
        public string BaseDir { get; set; }

        /// <summary>Optional top-level sub-folder (under <see cref="BaseDir"/>) for this source — e.g. the
        /// library display name. Files are saved beneath it so different libraries don't collide.</summary>
        public string RootFolder { get; set; }

        /// <summary>Optional columns whose per-row values become nested sub-folders (typically the
        /// MENU_GROUP columns), so files on disk mirror the menu hierarchy. Null/empty = flat.</summary>
        public IReadOnlyList<string> FolderColumns { get; set; }

        /// <summary>Default config for MBI_Sheet_Library.</summary>
        public static DownloadSourceConfig Default => new DownloadSourceConfig();
    }

    // ════════════════════════════════════════════════════════════
    // DOWNLOAD ENGINE
    // ════════════════════════════════════════════════════════════

    public class DownloadEngine : ILibraryFileCleaner
    {
        private const string SourceName = "DownloadEngine";

        private readonly ILoggerService _log;
        private readonly IHttpClientService _http;
        private readonly LocalDbManager _db;
        private readonly IStatusBarService _statusBar;

        public DownloadEngine(
            ILoggerService log,
            IHttpClientService http,
            LocalDbManager db,
            IStatusBarService statusBar)
        {
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _http = http ?? throw new ArgumentNullException(nameof(http));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _statusBar = statusBar ?? throw new ArgumentNullException(nameof(statusBar));
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 1: PUBLIC API
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Downloads a sheet and opens it in Excel.
        /// Uses cached file if available (Cached mode), or downloads fresh (Stream mode).
        /// </summary>
        public async Task<DownloadResult> DownloadAndOpenAsync(
            string sheetKey,
            DownloadMode mode = DownloadMode.Cached,
            bool forceRefresh = false,
            DownloadSourceConfig config = null)
        {
            config = config ?? DownloadSourceConfig.Default;
            var sw = System.Diagnostics.Stopwatch.StartNew();

            using (var scope = _statusBar.BeginScope("Download"))
            {
                try
                {
                    // ── Resolve URL from DB ──
                    var (url, name, format, subFolder) = ResolveUrl(sheetKey, config);
                    if (string.IsNullOrEmpty(url))
                        return DownloadResult.Fail(sheetKey, "No URL found in database.");

                    scope.Update("Download", $"Preparing {name ?? sheetKey}...");

                    if (mode == DownloadMode.Cached)
                    {
                        // ── CACHED MODE ──
                        string cachedPath = GetCachePath(sheetKey, name, format, subFolder, config.BaseDir);

                        // Serve from cache if exists, not forced, and URL hasn't changed
                        if (!forceRefresh && File.Exists(cachedPath) && !IsCacheStale(cachedPath, url)
                            && CachedFileUsable(sheetKey, cachedPath))
                        {
                            sw.Stop();
                            _log.LogInfo($"[{sheetKey}] Serving from cache: {cachedPath}", SourceName);
                            scope.Update("Open", $"Opening {name ?? sheetKey}...");
                            OpenFile(cachedPath);
                            scope.Complete($"Opened {name ?? sheetKey} (cached)");
                            return DownloadResult.Ok(sheetKey, cachedPath, name,
                                new FileInfo(cachedPath).Length, true, sw.Elapsed);
                        }

                        // Stream to disk (10-A: no full in-memory buffer)
                        scope.Update("Download", $"Downloading {name ?? sheetKey}...");
                        EnsureDirFor(cachedPath);
                        // ConfigureAwait(true): the continuation opens the file via Excel COM (OpenInExcel)
                        // and MUST resume on the VSTO UI thread — same rule as ExportEngine.SafeRenderToSheetAsync.
                        string cachedError = await StreamToDiskAsync(url, cachedPath, scope).ConfigureAwait(true);
                        if (cachedError != null)
                            return DownloadResult.Fail(sheetKey, cachedError);

                        long cachedSize = new FileInfo(cachedPath).Length;
                        if (cachedSize == 0)
                            return DownloadResult.Fail(sheetKey, "Empty response from server.");

                        SaveCacheMeta(cachedPath, url);

                        sw.Stop();
                        _log.LogInfo($"[{sheetKey}] Downloaded and cached: {cachedPath} ({cachedSize / 1024}KB)", SourceName);

                        // Open with the right app (Excel for spreadsheets, OS default for PDFs/others)
                        scope.Update("Open", $"Opening {name ?? sheetKey}...");
                        OpenFile(cachedPath);
                        scope.Complete($"Downloaded {name ?? sheetKey}");
                        return DownloadResult.Ok(sheetKey, cachedPath, name, cachedSize, false, sw.Elapsed);
                    }
                    else
                    {
                        // ── STREAM MODE ──
                        scope.Update("Download", $"Downloading {name ?? sheetKey}...");

                        // Temp file (auto-cleaned by OS); streamed to disk, not buffered (10-A).
                        // Extension comes from the Format column (e.g. .pdf) so PDFs aren't opened as Excel.
                        string streamFile = BuildDownloadFileName(name ?? sheetKey, format);
                        string streamBase = Path.GetFileNameWithoutExtension(streamFile);
                        string streamExt = Path.GetExtension(streamFile);
                        string tempPath = Path.Combine(Path.GetTempPath(),
                            streamBase + "_" + Guid.NewGuid().ToString("N").Substring(0, 6) + streamExt);

                        // ConfigureAwait(true): the continuation opens the file via Excel COM and must
                        // resume on the VSTO UI thread (see ExportEngine.SafeRenderToSheetAsync).
                        string streamError = await StreamToDiskAsync(url, tempPath, scope).ConfigureAwait(true);
                        if (streamError != null)
                            return DownloadResult.Fail(sheetKey, streamError);

                        long streamSize = new FileInfo(tempPath).Length;
                        if (streamSize == 0)
                            return DownloadResult.Fail(sheetKey, "Empty response from server.");

                        sw.Stop();
                        _log.LogInfo($"[{sheetKey}] Stream download: {tempPath} ({streamSize / 1024}KB)", SourceName);

                        // Open with the right app (Excel for spreadsheets, OS default for PDFs/others)
                        scope.Update("Open", $"Opening {name ?? sheetKey}...");
                        OpenFile(tempPath);
                        scope.Complete($"Opened {name ?? sheetKey}");
                        return DownloadResult.Ok(sheetKey, tempPath, name, streamSize, false, sw.Elapsed);
                    }
                }
                catch (Exception ex)
                {
                    sw.Stop();
                    _log.LogError($"[{sheetKey}] Download failed.", ex, SourceName);
                    scope.Complete("Download failed");
                    return DownloadResult.Fail(sheetKey, ex.Message);
                }
            }
        }

        /// <summary>
        /// Downloads a sheet to Paths.SheetsDir without opening it.
        /// Returns the file path.
        /// </summary>
        public async Task<string> DownloadToFileAsync(
            string sheetKey,
            bool forceRefresh = false,
            DownloadSourceConfig config = null)
        {
            config = config ?? DownloadSourceConfig.Default;

            var (url, name, format, subFolder) = ResolveUrl(sheetKey, config);
            if (string.IsNullOrEmpty(url)) return null;

            string cachedPath = GetCachePath(sheetKey, name, format, subFolder, config.BaseDir);

            if (!forceRefresh && File.Exists(cachedPath) && !IsCacheStale(cachedPath, url)
                && CachedFileUsable(sheetKey, cachedPath))
                return cachedPath;

            EnsureDirFor(cachedPath);
            if (await StreamToDiskAsync(url, cachedPath, null).ConfigureAwait(false) != null)
                return null;

            long size = new FileInfo(cachedPath).Length;
            if (size == 0) return null;

            SaveCacheMeta(cachedPath, url);
            _log.LogInfo($"[{sheetKey}] Saved to {cachedPath} ({size / 1024}KB)", SourceName);
            return cachedPath;
        }

        /// <summary>
        /// Downloads raw bytes without saving to disk.
        /// Useful for custom processing.
        /// </summary>
        public async Task<byte[]> DownloadBytesAsync(
            string sheetKey,
            DownloadSourceConfig config = null)
        {
            config = config ?? DownloadSourceConfig.Default;

            var (url, _, _, _) = ResolveUrl(sheetKey, config);
            if (string.IsNullOrEmpty(url)) return null;

            return await DownloadBytesInternal(url, null).ConfigureAwait(false);
        }

        /// <summary>
        /// Downloads and opens from a direct URL (no DB lookup).
        /// </summary>
        public async Task<DownloadResult> DownloadFromUrlAsync(
            string url,
            string displayName = null,
            DownloadMode mode = DownloadMode.Stream)
        {
            if (string.IsNullOrWhiteSpace(url))
                return DownloadResult.Fail("DIRECT", "Empty URL.");

            var sw = System.Diagnostics.Stopwatch.StartNew();
            string name = displayName ?? Path.GetFileNameWithoutExtension(url);

            using (var scope = _statusBar.BeginScope("Download"))
            {
                try
                {
                    scope.Update("Download", $"Downloading {name}...");

                    string path;
                    if (mode == DownloadMode.Cached)
                    {
                        path = Path.Combine(Paths.SheetsDir, SanitizeFileName(name) + GuessExtension(url));
                        EnsureSheetsDir();
                    }
                    else
                    {
                        path = Path.Combine(Path.GetTempPath(),
                            SanitizeFileName(name) + "_" + Guid.NewGuid().ToString("N").Substring(0, 6) + GuessExtension(url));
                    }

                    // Stream to disk (10-A) instead of buffering the whole file in memory.
                    // ConfigureAwait(true): the continuation opens the file via Excel COM and must resume
                    // on the VSTO UI thread (see ExportEngine.SafeRenderToSheetAsync).
                    string directError = await StreamToDiskAsync(url, path, scope).ConfigureAwait(true);
                    if (directError != null)
                        return DownloadResult.Fail("DIRECT", directError);

                    long size = new FileInfo(path).Length;
                    if (size == 0)
                        return DownloadResult.Fail("DIRECT", "Empty response.");

                    sw.Stop();
                    OpenFile(path);
                    scope.Complete($"Opened {name}");
                    return DownloadResult.Ok("DIRECT", path, name, size, false, sw.Elapsed);
                }
                catch (Exception ex)
                {
                    sw.Stop();
                    scope.Complete("Download failed");
                    return DownloadResult.Fail("DIRECT", ex.Message);
                }
            }
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 3: CACHE MANAGEMENT
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Checks if a sheet is cached locally.
        /// </summary>
        public bool IsCached(string sheetKey, string sheetName = null)
        {
            string path = GetCachePath(sheetKey, sheetName);
            return File.Exists(path);
        }

        /// <summary>
        /// Deletes a cached sheet file.
        /// </summary>
        public void ClearCache(string sheetKey, string sheetName = null)
        {
            string path = GetCachePath(sheetKey, sheetName);
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                    try { File.Delete(path + ".meta"); }
                    catch { /* [EXPECTED] best-effort sidecar delete; non-fatal. */ }

                    _log.LogDebug($"[{sheetKey}] Cache cleared: {path}", SourceName);
                }
            }
            catch (Exception ex)
            {
                _log.LogWarning($"[{sheetKey}] Failed to clear cache: {ex.Message}", SourceName);
            }
        }

        /// <summary>
        /// Deletes ALL downloaded files for a document library (its whole sub-folder under LibraryDir).
        /// Called by license enforcement when the user loses access to a library, so out-of-license files
        /// don't linger on disk. Best-effort — never throws.
        /// </summary>
        public void DeleteLibraryFiles(string libraryDisplayName)
        {
            if (string.IsNullOrWhiteSpace(libraryDisplayName)) return;
            try
            {
                string folder = Path.Combine(Paths.LibraryDir, SanitizeFileName(libraryDisplayName));
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, recursive: true);
                    _log.LogInfo($"License purge: deleted library files at '{Paths.SanitizePath(folder)}'.", SourceName);
                }
            }
            catch (Exception ex)
            {
                _log.LogWarning($"Failed to delete library files for '{libraryDisplayName}': {ex.Message}", SourceName);
            }
        }

        /// <summary>
        /// Clears all cached sheet files.
        /// </summary>
        public void ClearAllCache()
        {
            try
            {
                if (Directory.Exists(Paths.SheetsDir))
                {
                    foreach (var file in Directory.GetFiles(Paths.SheetsDir))
                    {
                        try { File.Delete(file); }
                        catch { /* [EXPECTED] best-effort delete; file may be locked. */ }
                    }
                    _log.LogInfo("All cached sheets cleared.", SourceName);
                }
            }
            catch (Exception ex)
            {
                _log.LogWarning($"Failed to clear sheet cache: {ex.Message}", SourceName);
            }
        }

        /// <summary>
        /// Gets the expected cache file path for a sheet.
        /// </summary>
        public string GetCachePath(string sheetKey, string sheetName = null, string format = null,
                                   string subFolder = null, string baseDir = null)
        {
            string root = string.IsNullOrEmpty(baseDir) ? Paths.SheetsDir : baseDir;
            string dir = string.IsNullOrEmpty(subFolder) ? root : Path.Combine(root, subFolder);
            return Path.Combine(dir, BuildDownloadFileName(sheetName ?? sheetKey, format));
        }

        /// <summary>Ensures the directory that will hold <paramref name="filePath"/> exists (idempotent).</summary>
        private static void EnsureDirFor(string filePath)
        {
            string dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        }

        /// <summary>
        /// Builds the on-disk file name. The extension is taken from <paramref name="format"/> (e.g. "PDF"
        /// → ".pdf") when supplied and not already present on the base name; otherwise the base name's own
        /// extension is kept, falling back to ".xlsx" (legacy spreadsheets). A base name that already ends
        /// with the format extension is left untouched (no double ".pdf.pdf").
        /// </summary>
        private static string BuildDownloadFileName(string name, string format)
        {
            string safe = SanitizeFileName(string.IsNullOrWhiteSpace(name) ? "download" : name);
            string ext = NormalizeFormatExt(format);
            if (ext == null)
                return Path.HasExtension(safe) ? safe : safe + ".xlsx";
            return safe.EndsWith(ext, StringComparison.OrdinalIgnoreCase) ? safe : safe + ext;
        }

        /// <summary>"PDF" / "pdf" / ".PDF" → ".pdf". Null/blank → null.</summary>
        private static string NormalizeFormatExt(string format)
        {
            if (string.IsNullOrWhiteSpace(format)) return null;
            string f = format.Trim().TrimStart('.').ToLowerInvariant();
            return f.Length == 0 ? null : "." + f;
        }

        /// <summary>
        /// Checks if cached file is stale (URL changed since last download).
        /// Stores URL hash in a .meta sidecar file next to the cached file.
        /// </summary>
        private bool IsCacheStale(string cachedPath, string currentUrl)
        {
            string metaPath = cachedPath + ".meta";
            try
            {
                if (!File.Exists(metaPath)) return true;  // no meta = assume stale
                string storedHash = File.ReadAllText(metaPath).Trim();
                string currentHash = ComputeUrlHash(currentUrl);
                return storedHash != currentHash;
            }
            catch { return true; }
        }

        /// <summary>
        /// Saves URL hash to .meta sidecar file after successful download.
        /// </summary>
        private static void SaveCacheMeta(string cachedPath, string url)
        {
            try
            {
                File.WriteAllText(cachedPath + ".meta", ComputeUrlHash(url));
            }
            catch
            {
                // [EXPECTED] The .meta sidecar only optimizes cache-staleness checks; failing
                // to write it just forces a re-download next time. Non-fatal.
            }
        }
        

        /// <summary>
        /// Simple deterministic hash of URL for cache invalidation.
        /// </summary>
        private static string ComputeUrlHash(string url)
        {
            if (string.IsNullOrEmpty(url)) return "EMPTY";
            int hash = 0;
            for (int i = 0; i < url.Length; i++)
                hash = (hash * 31) + url[i];
            return hash.ToString("X8");
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 4: CORE PIPELINE
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Resolves a SheetKey to its download URL and display name from SQLite.
        /// </summary>
        private (string url, string name, string format, string subFolder) ResolveUrl(
            string sheetKey, DownloadSourceConfig config)
        {
            if (string.IsNullOrWhiteSpace(sheetKey)) return (null, null, null, null);

            try
            {
                // One SELECT of the distinct columns we need: url + name (+ format) (+ folder columns).
                var cols = new List<string> { config.UrlColumn, config.NameColumn };
                if (!string.IsNullOrEmpty(config.FormatColumn)) cols.Add(config.FormatColumn);
                if (config.FolderColumns != null) cols.AddRange(config.FolderColumns);
                var selectCols = cols.Where(c => !string.IsNullOrEmpty(c))
                                     .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                string select = string.Join(", ", selectCols.Select(c => $"[{c}]"));

                var dt = _db.ExecuteDataTable(
                    $"SELECT {select} FROM [{config.TableName}] WHERE [{config.KeyColumn}] = @key",
                    new Dictionary<string, object> { { "@key", sheetKey } });

                if (dt == null || dt.Rows.Count == 0)
                {
                    _log.LogWarning($"[{sheetKey}] Not found in {config.TableName}.", SourceName);
                    return (null, null, null, null);
                }

                var row = dt.Rows[0];
                string url = Cell(row, config.UrlColumn);
                string name = Cell(row, config.NameColumn);
                string format = string.IsNullOrEmpty(config.FormatColumn) ? null : Cell(row, config.FormatColumn);
                string subFolder = BuildSubFolder(row, config);

                // MENU_DRIVE_URL: turn a Drive share/view link into a direct-download URL.
                if (config.ConvertDriveUrl)
                    url = DriveUrlResolver.ToDirectDownload(url);

                if (string.IsNullOrWhiteSpace(url) || !url.StartsWith("http"))
                {
                    _log.LogWarning($"[{sheetKey}] Invalid URL: '{url}'", SourceName);
                    return (null, name, format, subFolder);
                }

                return (url, name, format, subFolder);
            }
            catch (Exception ex)
            {
                _log.LogError($"[{sheetKey}] URL resolution failed.", ex, SourceName);
                return (null, null, null, null);
            }
        }

        private static string Cell(System.Data.DataRow row, string col)
            => (!string.IsNullOrEmpty(col) && row.Table.Columns.Contains(col) && row[col] != DBNull.Value)
                ? row[col].ToString()
                : null;

        /// <summary>
        /// Builds the relative sub-folder for a download from RootFolder + FolderColumns (typically the
        /// MENU_GROUP columns), so files on disk mirror the menu hierarchy. Each segment is sanitized; blank
        /// segments are skipped. Returns null when there is no sub-folder.
        /// </summary>
        private static string BuildSubFolder(System.Data.DataRow row, DownloadSourceConfig config)
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(config.RootFolder))
                parts.Add(SanitizeFileName(config.RootFolder));

            if (config.FolderColumns != null)
                foreach (var col in config.FolderColumns)
                {
                    string v = Cell(row, col);
                    if (!string.IsNullOrWhiteSpace(v)) parts.Add(SanitizeFileName(v));
                }

            return parts.Count == 0 ? null : Path.Combine(parts.ToArray());
        }

        /// <summary>
        /// Downloads raw bytes from a URL using HttpClientService.
        /// </summary>
        private async Task<byte[]> DownloadBytesInternal(string url, IStatusScope scope)
        {
            try
            {
                scope?.Update("Download", "Connecting...");
                var response = await _http.GetBytesAsync(url).ConfigureAwait(false);

                if (!response.Success)
                {
                    _log.LogWarning($"Download failed: {response.ErrorMessage} (HTTP {response.StatusCode})", SourceName);
                    return null;
                }

                return response.Data;
            }
            catch (Exception ex)
            {
                _log.LogError("Download bytes failed.", ex, SourceName);
                return null;
            }
        }

        /// <summary>
        /// 10-A: streams a URL straight to <paramref name="destPath"/> via the shared
        /// HttpClientService streaming API (no full in-memory byte[]). Writes to a ".part"
        /// sidecar first and renames on success, so a failed/partial download never replaces
        /// a good cache file. Returns true on success.
        /// </summary>
        /// <summary>
        /// Streams <paramref name="url"/> to <paramref name="destPath"/> through a ".part" file, and keeps it
        /// only when its first bytes fit the name (<see cref="DownloadedFileCheck"/>, #721): a web page sent
        /// in place of the file is deleted, never saved under the file's name. Returns null on success,
        /// otherwise the reason, as a sentence for the user.
        /// </summary>
        private async Task<string> StreamToDiskAsync(string url, string destPath, IStatusScope scope)
        {
            string partPath = destPath + ".part";
            try
            {
                TryDelete(partPath);

                var result = await _http.DownloadToFileAsync(url, partPath, scope).ConfigureAwait(false);
                if (!result.Success)
                {
                    _log.LogWarning($"Download failed: {result.ErrorMessage} (HTTP {result.StatusCode})", SourceName);
                    TryDelete(partPath);
                    return DownloadFailed;
                }

                string problem = DownloadedFileCheck.ProblemOnDisk(partPath, destPath);
                if (problem != null)
                {
                    _log.LogWarning($"Download refused for '{Path.GetFileName(destPath)}': {problem}", SourceName);
                    TryDelete(partPath);
                    return problem;
                }

                if (File.Exists(destPath)) File.Delete(destPath);
                File.Move(partPath, destPath);
                return null;
            }
            catch (Exception ex)
            {
                _log.LogError($"Streamed download to '{destPath}' failed.", ex, SourceName);
                TryDelete(partPath);
                return DownloadFailed;
            }
        }

        private const string DownloadFailed = "Download failed.";

        /// <summary>
        /// A cached file is served only when its first bytes fit its name (#721). One that does not, such
        /// as a web page saved before this check existed, is downloaded again.
        /// </summary>
        private bool CachedFileUsable(string sheetKey, string cachedPath)
        {
            string problem = DownloadedFileCheck.ProblemOnDisk(cachedPath);
            if (problem == null) return true;
            _log.LogWarning($"[{sheetKey}] Cached file is not usable, downloading it again: {problem}", SourceName);
            return false;
        }

        /// <summary>Best-effort file delete — logs at debug level, never throws.</summary>
        private void TryDelete(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path)) File.Delete(path);
            }
            catch (Exception ex)
            {
                _log.LogDebug($"Could not delete '{path}': {ex.Message}", SourceName);
            }
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 5: EXCEL INTEGRATION
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Opens a downloaded file with the RIGHT application, chosen by extension: spreadsheets open in
        /// Excel (as a workbook); everything else (PDF, Word, images, …) opens with the OS default handler.
        /// This makes Download/Stream type-agnostic — the transfer never assumed a file type, only the
        /// open step did.
        /// </summary>
        private void OpenFile(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return;
            if (IsSpreadsheet(filePath)) OpenInExcel(filePath);
            else OpenWithShell(filePath);
        }

        private static bool IsSpreadsheet(string path)
        {
            string ext = Path.GetExtension(path);
            if (string.IsNullOrEmpty(ext)) return false;
            switch (ext.ToLowerInvariant())
            {
                case ".xlsx":
                case ".xlsm":
                case ".xlsb":
                case ".xls":
                case ".csv":
                case ".tsv": return true;
                default: return false;
            }
        }

        /// <summary>
        /// Opens a file with the OS default application (UseShellExecute) — e.g. the default PDF viewer.
        /// </summary>
        private void OpenWithShell(string filePath)
        {
            try
            {
                System.Diagnostics.Process.Start(
                    new System.Diagnostics.ProcessStartInfo(filePath) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                _log.LogError($"Failed to open file with the default app: {filePath}", ex, SourceName);
                throw;
            }
        }

        /// <summary>
        /// Opens a file in Excel as a new workbook.
        /// </summary>
        private void OpenInExcel(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return;

            try
            {
                var app = Globals.ThisAddIn.Application;
                app.Workbooks.Open(
                    filePath,
                    UpdateLinks: false,
                    ReadOnly: true,
                    IgnoreReadOnlyRecommended: true);
            }
            catch (Exception ex)
            {
                _log.LogError($"Failed to open in Excel: {filePath}", ex, SourceName);
                throw;
            }
        }

        // ════════════════════════════════════════════════════════════
        // SECTION 6: HELPERS
        // ════════════════════════════════════════════════════════════

        /// <summary>
        /// Sanitizes a string for use as a file name.
        /// </summary>
        private static string SanitizeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "download";
            char[] invalid = Path.GetInvalidFileNameChars();
            foreach (var c in invalid) name = name.Replace(c, '_');
            if (name.Length > 100) name = name.Substring(0, 100);
            return name.Trim();
        }

        /// <summary>
        /// Guesses file extension from URL.
        /// </summary>
        private static string GuessExtension(string url)
        {
            if (string.IsNullOrEmpty(url)) return ".xlsx";

            string lower = url.ToLowerInvariant();
            if (lower.Contains(".csv")) return ".csv";
            if (lower.Contains(".tsv")) return ".tsv";
            if (lower.Contains(".xlsm")) return ".xlsm";
            if (lower.Contains(".xls") && !lower.Contains(".xlsx")) return ".xls";
            if (lower.Contains(".pdf")) return ".pdf";
            return ".xlsx";
        }

        /// <summary>
        /// Ensures the Sheets directory exists.
        /// </summary>
        private static void EnsureSheetsDir()
        {
            if (!Directory.Exists(Paths.SheetsDir))
                Directory.CreateDirectory(Paths.SheetsDir);
        }
    }
}