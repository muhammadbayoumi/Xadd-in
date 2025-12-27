using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.Core;
using mbiXaddin.Infrastructure.Logging;

namespace mbiXaddin.Infrastructure.Storage
{
    public interface IStorageService
    {
        void Initialize();
        Task WriteTextAsync(string path, string content);
        Task<string> ReadTextAsync(string path);
        string GetCacheFilePath(string key, string extension = "json");
        bool FileExists(string path);
        void DeleteFile(string path);
    }

    public sealed class StorageService : IStorageService
    {
        private const string SourceName = "Storage";
        private readonly ILoggerService _logger;

        // Caches verified directories to reduce redundant I/O checks
        private readonly HashSet<string> _verifiedDirectories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly object _dirLock = new object();
        private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);
        private static readonly HashSet<char> _invalidChars = new HashSet<char>(Path.GetInvalidFileNameChars());

        public StorageService(ILoggerService logger) => _logger = logger;

        public void Initialize()
        {
            try
            {
                lock (_dirLock)
                {
                    // Core directories from Paths.cs
                    EnsureDirectory(Paths.RoamingRoot);
                    EnsureDirectory(Paths.DatabaseDir);
                    EnsureDirectory(Paths.LocalRoot);
                    EnsureDirectory(Paths.LogsDir);
                    EnsureDirectory(Paths.CacheDir);
                }

                VerifyAccess(Paths.LocalRoot);
                VerifyAccess(Paths.RoamingRoot);

                _logger?.LogInfo("Storage system initialized successfully.");
            }
            catch (Exception ex)
            {
                _logger?.LogCritical("Storage initialization failed", ex);
                throw new InvalidOperationException("Critical: Storage access denied.", ex);
            }
        }

        public async Task WriteTextAsync(string path, string content)
        {
            if (string.IsNullOrWhiteSpace(path) || content == null) return;

            string tempPath = path + ".tmp";

            await RetryPolicyAsync(async () =>
            {
                EnsureDirectory(Path.GetDirectoryName(path));

                try
                {
                    using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    using (var writer = new StreamWriter(fs, Utf8NoBom))
                    {
                        await writer.WriteAsync(content).ConfigureAwait(false);
                        await writer.FlushAsync().ConfigureAwait(false);
                    }

                    // Atomic swap logic
                    if (File.Exists(path))
                        File.Replace(tempPath, path, null, true);
                    else
                        File.Move(tempPath, path);

                    return true;
                }
                finally { TryDelete(tempPath); }

            }, $"Write:{Path.GetFileName(path)}").ConfigureAwait(false);
        }

        public async Task<string> ReadTextAsync(string path)
        {
            if (!FileExists(path)) return null;

            return await RetryPolicyAsync(async () =>
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(fs, Utf8NoBom, true))
                {
                    return await reader.ReadToEndAsync().ConfigureAwait(false);
                }
            }, $"Read:{Path.GetFileName(path)}").ConfigureAwait(false);
        }

        public string GetCacheFilePath(string key, string ext = "json")
        {
            string cleanKey = Sanitize(key);
            string extension = (ext ?? "json").TrimStart('.').ToLower();
            return Path.Combine(Paths.CacheDir, $"{cleanKey}.{extension}");
        }

        public bool FileExists(string path) => !string.IsNullOrWhiteSpace(path) && File.Exists(path);

        public void DeleteFile(string path) { if (FileExists(path)) try { File.Delete(path); } catch { } }

        // --------------------------------------------------------------------------------
        // HELPERS
        // --------------------------------------------------------------------------------

        private void EnsureDirectory(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || _verifiedDirectories.Contains(path)) return;

            lock (_dirLock)
            {
                if (!Directory.Exists(path)) Directory.CreateDirectory(path);
                _verifiedDirectories.Add(path);
            }
        }

        private void VerifyAccess(string folder)
        {
            string probe = Path.Combine(folder, $".probe_{Guid.NewGuid():N}");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
        }

        private void TryDelete(string path) { try { if (File.Exists(path)) File.Delete(path); } catch { } }

        private string Sanitize(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "raw";
            char[] chars = name.ToCharArray();
            for (int i = 0; i < chars.Length; i++) if (_invalidChars.Contains(chars[i])) chars[i] = '_';
            return new string(chars);
        }

        private async Task<T> RetryPolicyAsync<T>(Func<Task<T>> op, string ctx)
        {
            for (int i = 1; i <= 3; i++)
            {
                try { return await op().ConfigureAwait(false); }
                catch (Exception ex) when (i < 3 && (ex is IOException || ex is UnauthorizedAccessException))
                {
                    await Task.Delay(100 * (int)Math.Pow(2, i - 1)).ConfigureAwait(false);
                }
            }
            throw new IOException($"Storage operation failed after retries: {ctx}");
        }
    }
}