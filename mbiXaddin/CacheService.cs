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
        private const string SourceName = "Cache";
        private const string CacheExtension = "json";

        private readonly IStorageService _storage;
        private readonly ILoggerService _logger;
        private readonly MemoryCache _memCache;
        private readonly SemaphoreSlim _ioGate = new SemaphoreSlim(1, 1);

        private static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
        {
            Formatting = Formatting.None,
            NullValueHandling = NullValueHandling.Ignore,
            DateFormatHandling = DateFormatHandling.IsoDateFormat
        };

        public CacheService(IStorageService storage, ILoggerService logger = null)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _logger = logger;
            // Unified naming from Identity
            _memCache = new MemoryCache($"{Identity.TechnicalName}_Cache");
        }

        public async Task SetAsync<T>(string key, T data, TimeSpan duration)
        {
            if (string.IsNullOrWhiteSpace(key) || data == null || duration <= TimeSpan.Zero) return;

            string keyHash = ComputeHash(key);
            try
            {
                // L1: RAM update
                _memCache.Set(key, data, new CacheItemPolicy { AbsoluteExpiration = DateTimeOffset.UtcNow.Add(duration) });

                // L2: Disk update
                var envelope = new CacheEnvelope<T> { Key = key, ExpireAtUtc = DateTime.UtcNow.Add(duration), Data = data };
                string json = JsonConvert.SerializeObject(envelope, JsonSettings);
                string filePath = _storage.GetCacheFilePath(keyHash, CacheExtension);

                await _ioGate.WaitAsync().ConfigureAwait(false);
                try { await _storage.WriteTextAsync(filePath, json).ConfigureAwait(false); }
                finally { _ioGate.Release(); }
            }
            catch (Exception ex) { _logger?.LogError($"Cache write failed: {keyHash.Substring(0, 8)}", ex); }
        }

        public async Task<T> GetAsync<T>(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return default;

            // Attempt L1
            if (_memCache.Get(key) is T memItem) return memItem;

            // Attempt L2
            string keyHash = ComputeHash(key);
            string filePath = _storage.GetCacheFilePath(keyHash, CacheExtension);

            await _ioGate.WaitAsync().ConfigureAwait(false);
            try
            {
                if (!_storage.FileExists(filePath)) return default;
                string json = await _storage.ReadTextAsync(filePath).ConfigureAwait(false);

                var envelope = JsonConvert.DeserializeObject<CacheEnvelope<T>>(json, JsonSettings);
                if (envelope == null || DateTime.UtcNow > envelope.ExpireAtUtc)
                {
                    _storage.DeleteFile(filePath);
                    return default;
                }

                // Hydrate L1
                var remaining = envelope.ExpireAtUtc - DateTime.UtcNow;
                if (remaining > TimeSpan.Zero)
                    _memCache.Set(key, envelope.Data, new CacheItemPolicy { AbsoluteExpiration = DateTimeOffset.UtcNow.Add(remaining) });

                return envelope.Data;
            }
            catch { return default; }
            finally { _ioGate.Release(); }
        }

        public async Task InvalidateAsync(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return;

            _memCache.Remove(key);
            string keyHash = ComputeHash(key);

            await _ioGate.WaitAsync().ConfigureAwait(false);
            try { _storage.DeleteFile(_storage.GetCacheFilePath(keyHash, CacheExtension)); }
            finally { _ioGate.Release(); }
        }

        public async Task ClearAllAsync()
        {
            try
            {
                _memCache.Trim(100);
                await _ioGate.WaitAsync().ConfigureAwait(false);
                try
                {
                    if (Directory.Exists(Paths.CacheDir))
                    {
                        foreach (var file in Directory.GetFiles(Paths.CacheDir, $"*.{CacheExtension}"))
                            try { File.Delete(file); } catch { }
                    }
                }
                finally { _ioGate.Release(); }
            }
            catch (Exception ex) { _logger?.LogError("Cache clear failed", ex); }
        }

        private static string ComputeHash(string input)
        {
            using (var sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(input ?? "none"));
                var sb = new StringBuilder(bytes.Length * 2);
                foreach (byte b in bytes) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        public void Dispose()
        {
            _memCache.Dispose();
            _ioGate.Dispose();
        }

        private sealed class CacheEnvelope<T>
        {
            public DateTime ExpireAtUtc { get; set; }
            public string Key { get; set; }
            public T Data { get; set; }
        }
    }
}