/* ========================================================================================================
 * CLASS: CacheService (Infrastructure.Caching)
 * --------------------------------------------------------------------------------------------------------
 * الفلسفة التصميمية:
 * 1. Hybrid Cache: سرعة الرام (L1) مع استمرارية القرص (L2).
 * 2. Hash-based Storage: تحويل المفاتيح لـ SHA256 لضمان توافق أسماء الملفات.
 * 3. Thread-Safe IO: استخدام بوابة سيمافور لمنع تصادم العمليات على القرص.
 * 4. Auto-Hydration: عند طلب كائن غير موجود بالرام، يتم جلبه من القرص وإعادة تغذية الرام به.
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
        private const string SourceName = "Cache";
        private const string CacheExtension = "json";

        private readonly IStorageService _storage;
        private readonly ILoggerService _logger;
        private readonly MemoryCache _memCache;

        // بوابة واحدة للتحكم في الوصول للقرص لمنع التداخل
        private static readonly SemaphoreSlim _ioGate = new SemaphoreSlim(1, 1);

        private static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
        {
            Formatting = Formatting.None,
            NullValueHandling = NullValueHandling.Ignore,
            DateFormatHandling = DateFormatHandling.IsoDateFormat,
            TypeNameHandling = TypeNameHandling.None
        };

        public CacheService(IStorageService storage, ILoggerService logger = null)
        {
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _logger = logger;

            // استخدام الاسم التقني النظيف لتعريف مساحة الكاش في الذاكرة
            _memCache = new MemoryCache($"{Identity.ToolNameSafe}_Cache");
        }

        // ------------------------------------------------------------------------------------------------
        // PUBLIC API
        // ------------------------------------------------------------------------------------------------

        public async Task SetAsync<T>(string key, T data, TimeSpan duration)
        {
            if (string.IsNullOrWhiteSpace(key) || data == null || duration <= TimeSpan.Zero) return;

            string keyHash = ComputeSha256(key);

            try
            {
                // L1: تحديث الذاكرة فوراً لأقصى سرعة
                _memCache.Set(key, data, new CacheItemPolicy
                {
                    AbsoluteExpiration = DateTimeOffset.UtcNow.Add(duration)
                });

                // L2: التجهيز للكتابة على القرص
                var envelope = new CacheEnvelope<T>
                {
                    Key = key,
                    ExpireAtUtc = DateTime.UtcNow.Add(duration),
                    Data = data
                };

                string json = JsonConvert.SerializeObject(envelope, JsonSettings);
                string filePath = _storage.GetCacheFilePath(keyHash, CacheExtension);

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
                _logger?.LogError($"Failed to cache item: {keyHash.Substring(0, 8)}", ex, SourceName);
            }
        }

        public async Task<T> GetAsync<T>(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return default;

            // المحاولة الأولى: من الذاكرة (L1) - سريعة جداً
            try
            {
                if (_memCache.Get(key) is T memItem) return memItem;
            }
            catch { /* تجاهل أخطاء الرام والتوجه للقرص */ }

            // المحاولة الثانية: من القرص (L2)
            string keyHash = ComputeSha256(key);
            string filePath = _storage.GetCacheFilePath(keyHash, CacheExtension);
            string json = null;

            await _ioGate.WaitAsync().ConfigureAwait(false);
            try
            {
                if (!_storage.FileExists(filePath)) return default;
                json = await _storage.ReadTextAsync(filePath).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger?.LogError($"Disk read failed for cache: {keyHash.Substring(0, 8)}", ex, SourceName);
                return default;
            }
            finally
            {
                _ioGate.Release();
            }

            if (string.IsNullOrWhiteSpace(json)) return default;

            try
            {
                var envelope = JsonConvert.DeserializeObject<CacheEnvelope<T>>(json, JsonSettings);

                if (envelope == null || DateTime.UtcNow > envelope.ExpireAtUtc)
                {
                    _storage.DeleteFile(filePath); // تنظيف الكاش المنتهي
                    return default;
                }

                // إعادة تغذية الذاكرة (Hydration) لتسريع الطلب القادم
                var remaining = envelope.ExpireAtUtc - DateTime.UtcNow;
                if (remaining > TimeSpan.Zero)
                {
                    _memCache.Set(key, envelope.Data, new CacheItemPolicy { AbsoluteExpiration = DateTimeOffset.UtcNow.Add(remaining) });
                }

                return envelope.Data;
            }
            catch
            {
                _storage.DeleteFile(filePath); // حذف الملف إذا كان تالفاً
                return default;
            }
        }

        public async Task InvalidateAsync(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return;

            _memCache.Remove(key);
            string keyHash = ComputeSha256(key);
            string filePath = _storage.GetCacheFilePath(keyHash, CacheExtension);

            await _ioGate.WaitAsync().ConfigureAwait(false);
            try
            {
                _storage.DeleteFile(filePath);
            }
            finally
            {
                _ioGate.Release();
            }
        }

        public async Task ClearAllAsync()
        {
            try
            {
                // مسح الرام
                _memCache.Trim(100);

                // مسح القرص
                await _ioGate.WaitAsync().ConfigureAwait(false);
                try
                {
                    var dirPath = Paths.CacheDir;
                    if (!Directory.Exists(dirPath)) return;

                    var files = Directory.GetFiles(dirPath, $"*.{CacheExtension}");
                    foreach (var file in files)
                    {
                        try { File.Delete(file); } catch { }
                    }
                }
                finally
                {
                    _ioGate.Release();
                }

                _logger?.LogInfo("All cache has been cleared.", SourceName);
            }
            catch (Exception ex)
            {
                _logger?.LogError("Failed to clear all cache.", ex, SourceName);
            }
        }

        // ------------------------------------------------------------------------------------------------
        // HELPERS
        // ------------------------------------------------------------------------------------------------

        private static string ComputeSha256(string input)
        {
            if (string.IsNullOrEmpty(input)) return "none";

            using (var sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(input));
                var sb = new StringBuilder(bytes.Length * 2);
                for (int i = 0; i < bytes.Length; i++)
                    sb.Append(bytes[i].ToString("x2"));
                return sb.ToString();
            }
        }

        public void Dispose()
        {
            _memCache?.Dispose();
        }

        private sealed class CacheEnvelope<T>
        {
            public DateTime ExpireAtUtc { get; set; }
            public string Key { get; set; }
            public T Data { get; set; }
        }
    }
}