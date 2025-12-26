/* ========================================================================================================
 * CLASS: StorageService (Infrastructure.Storage)
 * --------------------------------------------------------------------------------------------------------
 * RESPONSIBILITY:
 *   - Centralized file system abstraction (directories + read/write/delete).
 *   - Atomic Writes (prevents corruption).
 *   - Retry Logic (handles transient locks: OneDrive/Dropbox/Antivirus/Notepad).
 *
 * NOTES (per new plan):
 *   - StorageService is responsible for creating required directories (including LogsDir + CacheDir).
 *   - Cache retention/cleanup policy is NOT handled here (belongs to CacheService).
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Logging;

namespace mbiXaddin.Infrastructure.Storage
{
    public interface IStorageService
    {
        void Initialize();

        Task WriteTextAsync(string path, string content);

        /// <summary>Returns null if the file does not exist.</summary>
        Task<string> ReadTextAsync(string path);

        /// <summary>Returns a full path inside the centralized CacheDir.</summary>
        string GetCacheFilePath(string key, string extension = "json");

        bool FileExists(string path);

        void DeleteFile(string path);
    }

    public sealed class StorageService : IStorageService
    {
        private const string SourceName = "StorageService";

        private readonly ILoggerService _logger;

        // Cache dir is defined in Paths (no overlap/decision here)
        private readonly string _cacheDirectory = Paths.CacheDir;

        private static readonly HashSet<char> _invalidFileNameChars =
            new HashSet<char>(Path.GetInvalidFileNameChars());

        private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        public StorageService(ILoggerService logger)
        {
            _logger = logger; // can be null
        }

        // ------------------------------------------------------------------------------------------------
        // INITIALIZATION
        // ------------------------------------------------------------------------------------------------
        public void Initialize()
        {
            _logger?.LogDebug("Initializing Storage subsystem...", SourceName);

            try
            {
                // Create required directories (StorageService owns directory creation)
                EnsureDirectory(Paths.RoamingRoot);
                EnsureDirectory(Paths.DatabaseDir);

                EnsureDirectory(Paths.LocalRoot);
                EnsureDirectory(Paths.LogsDir);
                EnsureDirectory(Paths.IconsDir);

                EnsureDirectory(Paths.CacheDir);

                // Fail-fast if we can't write
                VerifyWriteAccess(Paths.LocalRoot);
                VerifyWriteAccess(Paths.RoamingRoot);

                _logger?.LogInfo("Storage initialized successfully.", SourceName);
            }
            catch (Exception ex)
            {
                _logger?.LogCritical("Storage initialization failed!", ex, SourceName);
                throw new InvalidOperationException("Critical infrastructure error: storage access denied.", ex);
            }
        }

        // ------------------------------------------------------------------------------------------------
        // PUBLIC OPERATIONS
        // ------------------------------------------------------------------------------------------------

        public string GetCacheFilePath(string key, string extension = "json")
        {
            var cleanKey = SanitizeFileName(key);

            var ext = (extension ?? "json").Trim();
            if (ext.StartsWith(".", StringComparison.Ordinal)) ext = ext.Substring(1);
            if (string.IsNullOrWhiteSpace(ext)) ext = "json";

            return Path.Combine(_cacheDirectory, $"{cleanKey}.{ext}");
        }

        public bool FileExists(string path) => !string.IsNullOrWhiteSpace(path) && File.Exists(path);

        public async Task WriteTextAsync(string path, string content)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentNullException(nameof(path));
            if (content is null) throw new ArgumentNullException(nameof(content));

            var tempPath = path + ".tmp";

            await RetryPolicyAsync(async () =>
            {
                var dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir))
                    EnsureDirectory(dir);

                try
                {
                    // Write to temp (exclusive lock)
                    using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    using (var writer = new StreamWriter(fs, Utf8NoBom))
                    {
                        await writer.WriteAsync(content).ConfigureAwait(false);
                        await writer.FlushAsync().ConfigureAwait(false);
                    }

                    // Atomic-ish swap:
                    // - If target exists: File.Replace (best on Windows)
                    // - Else: Move temp to target
                    if (File.Exists(path))
                    {
                        File.Replace(tempPath, path, destinationBackupFileName: null, ignoreMetadataErrors: true);
                    }
                    else
                    {
                        File.Move(tempPath, path);
                    }

                    return true;
                }
                finally
                {
                    // Cleanup temp if something failed before replace/move
                    TryDeleteBestEffort(tempPath);
                }

            }, $"Write: {Path.GetFileName(path)}").ConfigureAwait(false);
        }

        public async Task<string> ReadTextAsync(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentNullException(nameof(path));
            if (!File.Exists(path)) return null;

            return await RetryPolicyAsync(async () =>
            {
                // FileShare.ReadWrite allows reading even if something has it open
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(fs, Utf8NoBom, detectEncodingFromByteOrderMarks: true))
                {
                    return await reader.ReadToEndAsync().ConfigureAwait(false);
                }
            }, $"Read: {Path.GetFileName(path)}").ConfigureAwait(false);
        }

        public void DeleteFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;

            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning($"Delete failed for {path}: {ex.Message}", SourceName);
            }
        }

        // ------------------------------------------------------------------------------------------------
        // HELPERS
        // ------------------------------------------------------------------------------------------------

        private static void EnsureDirectory(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;

            if (!Directory.Exists(path))
                Directory.CreateDirectory(path);
        }

        private static void VerifyWriteAccess(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) throw new ArgumentNullException(nameof(folder));

            var testFile = Path.Combine(folder, $".probe_{Guid.NewGuid():N}");
            try
            {
                File.WriteAllText(testFile, "ok", Utf8NoBom);
                File.Delete(testFile);
            }
            catch (Exception ex)
            {
                throw new UnauthorizedAccessException($"Write access denied to: {folder}", ex);
            }
        }

        private static void TryDeleteBestEffort(string path)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                    File.Delete(path);
            }
            catch { /* best-effort */ }
        }

        private static string SanitizeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "undefined";

            var chars = name.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (_invalidFileNameChars.Contains(chars[i]))
                    chars[i] = '_';
            }
            return new string(chars);
        }

        // ------------------------------------------------------------------------------------------------
        // RETRY POLICY
        // ------------------------------------------------------------------------------------------------

        private async Task<T> RetryPolicyAsync<T>(Func<Task<T>> operation, string context)
        {
            const int maxRetries = 3;
            int attempt = 0;

            while (true)
            {
                try
                {
                    return await operation().ConfigureAwait(false);
                }
                catch (IOException ex)
                {
                    attempt++;
                    if (attempt > maxRetries)
                    {
                        _logger?.LogError($"I/O failure after {maxRetries} retries [{context}]", ex, SourceName);
                        throw;
                    }

                    await Task.Delay(BackoffMs(attempt)).ConfigureAwait(false);
                }
                catch (UnauthorizedAccessException ex)
                {
                    // Can be transient (AV/OneDrive locking) in some environments
                    attempt++;
                    if (attempt > maxRetries)
                    {
                        _logger?.LogError($"Access failure after {maxRetries} retries [{context}]", ex, SourceName);
                        throw;
                    }

                    await Task.Delay(BackoffMs(attempt)).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _logger?.LogError($"Fatal error [{context}]", ex, SourceName);
                    throw;
                }
            }
        }

        private static int BackoffMs(int attempt)
        {
            // Exponential Backoff: 100ms, 200ms, 400ms...
            return 100 * (int)Math.Pow(2, Math.Max(0, attempt - 1));
        }
    }
}
