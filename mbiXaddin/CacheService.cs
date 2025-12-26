/* ========================================================================================================
 * CLASS: CacheService (Infrastructure.Caching)
 * --------------------------------------------------------------------------------------------------------
 * Responsibility:
 *   - Hybrid cache:
 *       * L1: In-memory (MemoryCache) for fast access.
 *       * L2: Persistent JSON files (via IStorageService) for cross-session caching.
 *   - Thread-safe disk access using a single IO gate (SemaphoreSlim).
 *   - Envelope metadata (expiry + original key) to validate cache correctness.
 *
 * Notes (per new plan):
 *   - No IAppConfiguration.
 *   - Uses mbiXaddin.Core.Identity.ToolName for naming.
 *   - Cache directory comes from Paths.CacheDir (and is expected to be created by StorageService.Initialize()).
 *   - ClearAllAsync deletes cache files directly (best-effort), same philosophy as logs cleanup.
 * ======================================================================================================== */

using System;
using System.IO;
using System.Runtime.Caching;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Logging;
using mbiXaddin.Infrastructure.Storage;
using Newtonsoft.Json;

namespace mbiXaddin.Infrastructure.Caching
{
    public interface ICacheService
    {
        Task SetAsync<T>(string key, T data, TimeSpan duration);
        Task<T> GetAsync<T>(string key);
        Task InvalidateAsync(string key);
        Task ClearAllAsync();
    }

    public sealed class CacheService : ICacheService, IDisposable
    {
        private const string SourceName = "CacheService";
        private const string CacheExtension = "json";

        private readonly IStorageService _storage;
        private readonly ILoggerService _logger; // optional
        private readonly MemoryCache _memCache;

        // Single gate: prevents disk races and avoids partial reads during ClearAll.
        private static readonly SemaphoreSlim _ioGate = new SemaphoreSlim(1, 1);

        private static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
        {
            Formatting = Newtonsoft.Json.Formatting.None,
            NullValueHandling = NullValueHandling.Ignore,
            DateFormatHandling = DateFormatHandling.IsoDateFormat,
            TypeNameHandling = TypeNameHandling.None
        };

        // Used only for ClearAll enumeration (deletes like logs).
        private readonly string _cacheDirectory = Paths.CacheDir;

        public CacheService(IStorageService storage, ILoggerService logger = null)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _logger = logger;

            var safeToolName = SanitizeNameForCache(Identity.ToolName);
            _memCache = new MemoryCache($"{safeToolName}_MemCache");
        }

        public async Task SetAsync<T>(string key, T data, TimeSpan duration)
        {
            if (string.IsNullOrWhiteSpace(key) || data == null || duration <= TimeSpan.Zero)
                return;

            string hash = null;

            try
            {
                // L1: Memory
                _memCache.Set(key, data, new CacheItemPolicy
                {
                    AbsoluteExpiration = DateTimeOffset.UtcNow.Add(duration)
                });

                // L2: Disk
                var envelope = new CacheEnvelope<T>
                {
                    Key = key,
                    ExpireAtUtc = DateTime.UtcNow.Add(duration),
                    Data = data
                };

                string json = JsonConvert.SerializeObject(envelope, JsonSettings);

                hash = Sha256Hex(key);
                string filePath = _storage.GetCacheFilePath(hash, CacheExtension);

                await _ioGate.WaitAsync().ConfigureAwait(false);
                try
                {
                    await _storage.WriteTextAsync(filePath, json).ConfigureAwait(false);
                }
                finally
                {
                    _ioGate.Release();
                }
            }
            catch (Exception ex)
            {
                _logger?.LogWarning($"SetAsync failed (keyId={KeyId(hash)}).", SourceName);
                _logger?.LogError("SetAsync exception.", ex, SourceName);
            }
        }

        public async Task<T> GetAsync<T>(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
                return default;

            // L1: Memory
            try
            {
                if (_memCache.Get(key) is T memItem)
                    return memItem;
            }
            catch
            {
                // Ignore L1 issues; fallback to disk.
            }

            string hash = Sha256Hex(key);
            string filePath = _storage.GetCacheFilePath(hash, CacheExtension);

            string json = null;

            // L2: Disk read (guarded)
            try
            {
                await _ioGate.WaitAsync().ConfigureAwait(false);
                try
                {
                    if (!_storage.FileExists(filePath))
                        return default;

                    json = await _storage.ReadTextAsync(filePath).ConfigureAwait(false);
                }
                finally
                {
                    _ioGate.Release();
                }
            }
            catch (Exception ex)
            {
                _logger?.LogDebug($"Disk read failed (keyId={KeyId(hash)}).", SourceName);
                _logger?.LogError("GetAsync disk read exception.", ex, SourceName);
                return default;
            }

            if (string.IsNullOrWhiteSpace(json))
                return default;

            // Deserialize + validate envelope
            CacheEnvelope<T> envelope;
            try
            {
                envelope = JsonConvert.DeserializeObject<CacheEnvelope<T>>(json, JsonSettings);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning($"Cache file corrupted; deleting (keyId={KeyId(hash)}).", SourceName);
                _logger?.LogError("GetAsync deserialize exception.", ex, SourceName);
                InvalidateFileBestEffort(filePath);
                return default;
            }

            if (envelope == null)
            {
                _logger?.LogWarning($"Cache envelope null; deleting (keyId={KeyId(hash)}).", SourceName);
                InvalidateFileBestEffort(filePath);
                return default;
            }

            if (DateTime.UtcNow > envelope.ExpireAtUtc)
            {
                _logger?.LogDebug($"Cache expired; deleting (keyId={KeyId(hash)}).", SourceName);
                InvalidateFileBestEffort(filePath);
                return default;
            }

            // Hydrate L1 (remaining TTL)
            try
            {
                var remaining = envelope.ExpireAtUtc - DateTime.UtcNow;
                if (remaining > TimeSpan.Zero)
                {
                    _memCache.Set(key, envelope.Data, new CacheItemPolicy
                    {
                        AbsoluteExpiration = DateTimeOffset.UtcNow.Add(remaining)
                    });
                }
            }
            catch
            {
                // Ignore L1 hydration issues.
            }

            return envelope.Data;
        }

        public Task InvalidateAsync(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
                return Task.CompletedTask;

            try
            {
                _memCache.Remove(key);

                var hash = Sha256Hex(key);
                var filePath = _storage.GetCacheFilePath(hash, CacheExtension);

                InvalidateFileBestEffort(filePath);

                _logger?.LogDebug($"Cache invalidated (keyId={KeyId(hash)}).", SourceName);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning("InvalidateAsync failed.", SourceName);
                _logger?.LogError("InvalidateAsync exception.", ex, SourceName);
            }

            return Task.CompletedTask;
        }

        public async Task ClearAllAsync()
        {
            try
            {
                // L1: clear everything
                _memCache.Trim(100);

                // L2: delete cache files directly (like logs), best-effort
                if (string.IsNullOrWhiteSpace(_cacheDirectory) || !Directory.Exists(_cacheDirectory))
                {
                    _logger?.LogDebug("ClearAllAsync: cache directory missing; nothing to clear.", SourceName);
                    return;
                }

                int deleted = 0;

                await _ioGate.WaitAsync().ConfigureAwait(false);
                try
                {
                    var dir = new DirectoryInfo(_cacheDirectory);

                    foreach (var file in dir.EnumerateFiles($"*.{CacheExtension}"))
                    {
                        try { file.Delete(); deleted++; } catch { }
                    }

                    // Clean leftovers from atomic writes (if any)
                    foreach (var file in dir.EnumerateFiles("*.tmp"))
                    {
                        try { file.Delete(); deleted++; } catch { }
                    }
                    foreach (var file in dir.EnumerateFiles($"*.{CacheExtension}.tmp"))
                    {
                        try { file.Delete(); deleted++; } catch { }
                    }
                }
                finally
                {
                    _ioGate.Release();
                }

                _logger?.LogInfo($"Cache cleared. Deleted files: {deleted}.", SourceName);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning("ClearAllAsync failed.", SourceName);
                _logger?.LogError("ClearAllAsync exception.", ex, SourceName);
            }
        }

        public void Dispose()
        {
            try { _memCache?.Dispose(); } catch { }
            // _ioGate is static; do not dispose.
        }

        // =================================================================================================
        // Helpers
        // =================================================================================================

        private static string SanitizeNameForCache(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "mbiXaddin";
            return name.Trim().Replace(" ", "_");
        }

        private static string Sha256Hex(string input)
        {
            using (var sha = SHA256.Create())
            {
                var bytes = Encoding.UTF8.GetBytes(input);
                var hash = sha.ComputeHash(bytes);

                var sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                    sb.Append(hash[i].ToString("x2"));

                return sb.ToString();
            }
        }

        private static string KeyId(string hash)
        {
            if (string.IsNullOrEmpty(hash)) return "n/a";
            return hash.Length <= 8 ? hash : hash.Substring(0, 8);
        }

        private static void InvalidateFileBestEffort(string path)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path)) return;
                if (File.Exists(path)) File.Delete(path);
            }
            catch
            {
                // best-effort
            }
        }

        private sealed class CacheEnvelope<T>
        {
            public DateTime ExpireAtUtc { get; set; }
            public string Key { get; set; }
            public T Data { get; set; }
        }
    }
}
