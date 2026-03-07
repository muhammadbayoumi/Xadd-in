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
        private const string CacheExtension = "json";
        private readonly IStorageService _storage;
        private readonly ILoggerService _logger;
        // أزلنا كلمة readonly لكي نتمكن من إعادة إنشائه عند تفريغ الكاش بالكامل
        private MemoryCache _memCache;

        // بوابات منفصلة لتقليل عنق الزجاجة: بوابة للكتابة العامة وبوابة للقراءة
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
            _memCache = new MemoryCache(Identity.TechnicalName + "_Cache");
        }

        public async Task SetAsync<T>(string key, T data, TimeSpan duration)
        {
            if (string.IsNullOrWhiteSpace(key) || data == null || duration <= TimeSpan.Zero) return;

            string keyHash = ComputeHash(key);
            try
            {
                // L1: RAM update (خارج القفل لسرعة التنفيذ)
                _memCache.Set(key, data, new CacheItemPolicy { AbsoluteExpiration = DateTimeOffset.UtcNow.Add(duration) });

                // L2: Disk update
                var envelope = new CacheEnvelope<T> { Key = key, ExpireAtUtc = DateTime.UtcNow.Add(duration), Data = data };
                string json = JsonConvert.SerializeObject(envelope, JsonSettings);
                string filePath = _storage.GetCacheFilePath(keyHash, CacheExtension);

                await _ioGate.WaitAsync().ConfigureAwait(false);
                try
                {
                    await _storage.WriteTextAsync(filePath, json).ConfigureAwait(false);
                }
                finally { _ioGate.Release(); }
            }
            catch (Exception ex)
            {
                _logger?.LogError("Cache write failed for key hash: " + keyHash.Substring(0, Math.Min(8, keyHash.Length)), ex);
            }
        }

        public async Task<T> GetAsync<T>(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return default(T);

            // Attempt L1 (Fastest) - لا يحتاج لقفل
            if (_memCache.Get(key) is T memItem) return memItem;

            // Attempt L2 (Disk)
            string keyHash = ComputeHash(key);
            string filePath = _storage.GetCacheFilePath(keyHash, CacheExtension);

            CacheEnvelope<T> envelope = null;
            bool shouldHydrate = false;
            TimeSpan remaining = TimeSpan.Zero;

            await _ioGate.WaitAsync().ConfigureAwait(false);
            try
            {
                if (!_storage.FileExists(filePath)) return default(T);

                string json = await _storage.ReadTextAsync(filePath).ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(json)) return default(T);

                try
                {
                    envelope = JsonConvert.DeserializeObject<CacheEnvelope<T>>(json, JsonSettings);
                }
                catch (JsonException)
                {
                    // حل مشكلة الملفات التالفة
                    _storage.DeleteFile(filePath);
                    return default(T);
                }

                if (envelope == null || DateTime.UtcNow > envelope.ExpireAtUtc)
                {
                    _storage.DeleteFile(filePath);
                    return default(T);
                }

                // تجهيز المتغيرات للـ Hydration خارج القفل
                remaining = envelope.ExpireAtUtc - DateTime.UtcNow;
                if (remaining > TimeSpan.Zero)
                {
                    shouldHydrate = true;
                }
            }
            catch (Exception ex)
            {
                _logger?.LogWarning("Cache read error for: " + keyHash + ". Error: " + ex.Message);
                return default(T);
            }
            finally
            {
                _ioGate.Release();
            }

            // Hydrate L1 (RAM) لسرعة الوصول في المرة القادمة - يتم التنفيذ بعد تحرير القفل لضمان أداء عالي
            if (shouldHydrate && envelope != null)
            {
                _memCache.Set(key, envelope.Data, new CacheItemPolicy { AbsoluteExpiration = DateTimeOffset.UtcNow.Add(remaining) });
                return envelope.Data;
            }

            return default(T);
        }

        public async Task InvalidateAsync(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return;

            // إزالة من الرامات خارج القفل
            _memCache.Remove(key);

            string keyHash = ComputeHash(key);

            await _ioGate.WaitAsync().ConfigureAwait(false);
            try
            {
                _storage.DeleteFile(_storage.GetCacheFilePath(keyHash, CacheExtension));
            }
            finally { _ioGate.Release(); }
        }

        public async Task ClearAllAsync()
        {
            try
            {
                // مسح الذاكرة بالكامل وتجديدها فوراً
                var oldCache = Interlocked.Exchange(ref _memCache, new MemoryCache(Identity.TechnicalName + "_Cache_" + Guid.NewGuid().ToString("N")));
                oldCache.Dispose();

                await _ioGate.WaitAsync().ConfigureAwait(false);
                try
                {
                    if (Directory.Exists(Paths.CacheDir))
                    {
                        var files = Directory.GetFiles(Paths.CacheDir, "*." + CacheExtension);
                        foreach (var file in files)
                        {
                            try { File.Delete(file); } catch { /* Ignore locked files */ }
                        }
                    }
                }
                finally { _ioGate.Release(); }
            }
            catch (Exception ex) { _logger?.LogError("Cache clear all failed", ex); }
        }

        private static string ComputeHash(string input)
        {
            if (input == null) input = "none";

            // تحسين الأداء: استخدام BitConverter أسرع وأقل استهلاكاً للذاكرة من الـ StringBuilder
            using (var sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(input));
                return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
            }
        }

        public void Dispose()
        {
            _memCache?.Dispose();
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