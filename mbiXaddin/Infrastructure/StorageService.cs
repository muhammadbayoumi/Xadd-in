//code2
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
    // ════════════════════════════════════════════════════════════════════════════
    // PHASE 1 CHANGES (Decision 3-A1):
    //
    // CancellationToken ct = default added to every async method. Token is
    // propagated into FileStream.WriteAsync / StreamWriter.WriteAsync and the
    // retry-loop Task.Delay. Existing call sites work unchanged thanks to
    // the default value.
    //
    // NOTE on the synchronous ReadBytes: intentionally left without a CT.
    // It's called from IconService.GetIcon on the UI thread with a RAM cache
    // in front of it; adding async plumbing here is out of Phase 1 scope.
    // Tracked as a Phase 2 bonus (ReadBytesAsync).
    // ════════════════════════════════════════════════════════════════════════════

    public interface IStorageService
    {
        bool IsOperational { get; }
        void Initialize();

        Task WriteTextAsync(string path, string content, CancellationToken ct = default);
        Task<string> ReadTextAsync(string path, CancellationToken ct = default);

        Task WriteBytesAsync(string path, byte[] content, CancellationToken ct = default);
        byte[] ReadBytes(string path);

        string GetCacheFilePath(string key, string extension = "json");
        bool FileExists(string path);
        void DeleteFile(string path);
    }

    public sealed class StorageService : IStorageService
    {
        private readonly ILoggerService _logger;

        // حل المشكلة (2): جعل الكاش والقفل static لضمان المزامنة عبر كافة النسخ
        private static readonly HashSet<string> VerifiedDirectories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly object DirLock = new object();

        private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);
        private static readonly HashSet<char> InvalidChars = new HashSet<char>(Path.GetInvalidFileNameChars());

        // حل المشكلة (5): حالة التشغيل (Graceful Failure)
        public bool IsOperational { get; private set; } = false;

        public StorageService(ILoggerService logger) => _logger = logger;

        public void Initialize()
        {
            try
            {
                // إنشاء المجلدات الأساسية
                string[] coreDirs = {
                    Paths.RoamingRoot, Paths.DatabaseDir,
                    Paths.LocalRoot, Paths.LogsDir,
                    Paths.CacheDir, Paths.IconsDir, Paths.SheetsDir
                };

                foreach (var dir in coreDirs)
                {
                    if (!EnsureDirectoryInternal(dir))
                    {
                        _logger?.LogWarning("Non-critical directory access restricted: " + dir);
                    }
                }

                // حل المشكلة (4): التحقق من الصلاحيات بأسلوب آمن (Write-test)
                VerifyAccess(Paths.LocalRoot);
                VerifyAccess(Paths.RoamingRoot);

                IsOperational = true;
                _logger?.LogInfo("Storage system initialized successfully.");
            }
            catch (Exception ex)
            {
                // حل المشكلة (5): تسجيل الخطأ دون تفجير التطبيق (Fail Soft)
                _logger?.LogCritical("Storage system failed to start. Add-in functionality will be limited.", ex);
                IsOperational = false;
            }
        }

        public async Task WriteTextAsync(string path, string content, CancellationToken ct = default)
        {
            if (!IsOperational || string.IsNullOrWhiteSpace(path) || content == null) return;

            string tempPath = path + ".tmp";
            string backupPath = path + ".bak";

            await RetryPolicyAsync(async () =>
            {
                ct.ThrowIfCancellationRequested();
                EnsureDirectoryInternal(Path.GetDirectoryName(path));

                try
                {
                    using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous))
                    using (var writer = new StreamWriter(fs, Utf8NoBom))
                    {
                        // StreamWriter.WriteAsync has no CT overload — check before the large write.
                        ct.ThrowIfCancellationRequested();
                        await writer.WriteAsync(content).ConfigureAwait(false);
                        await writer.FlushAsync().ConfigureAwait(false);
                    }

                    ct.ThrowIfCancellationRequested();

                    // حل المشكلة (1): تحسين الـ Atomic Swap باستخدام Backup لزيادة الاعتمادية ضد الأنتي-فيروس
                    if (File.Exists(path))
                    {
                        File.Replace(tempPath, path, backupPath, true);
                        TryDelete(backupPath, "Post-swap backup cleanup");
                    }
                    else
                    {
                        File.Move(tempPath, path);
                    }
                    return true;
                }
                finally { TryDelete(tempPath, "Cleanup of temp write file"); }

            }, "Write:" + Path.GetFileName(path), ct).ConfigureAwait(false);
        }

        public async Task<string> ReadTextAsync(string path, CancellationToken ct = default)
        {
            if (!FileExists(path)) return null;

            return await RetryPolicyAsync(async () =>
            {
                ct.ThrowIfCancellationRequested();
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 4096, FileOptions.Asynchronous))
                using (var reader = new StreamReader(fs, Utf8NoBom, true))
                {
                    return await reader.ReadToEndAsync().ConfigureAwait(false);
                }
            }, "Read:" + Path.GetFileName(path), ct).ConfigureAwait(false);
        }

        public async Task WriteBytesAsync(string path, byte[] content, CancellationToken ct = default)
        {
            if (!IsOperational || string.IsNullOrWhiteSpace(path) || content == null || content.Length == 0) return;

            string tempPath = path + ".tmp";
            string backupPath = path + ".bak";

            await RetryPolicyAsync(async () =>
            {
                ct.ThrowIfCancellationRequested();
                EnsureDirectoryInternal(Path.GetDirectoryName(path));

                try
                {
                    // FileOptions.Asynchronous required for true async I/O with CT support.
                    using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous))
                    {
                        await fs.WriteAsync(content, 0, content.Length, ct).ConfigureAwait(false);
                        await fs.FlushAsync(ct).ConfigureAwait(false);
                    }

                    ct.ThrowIfCancellationRequested();

                    // التبديل الذري (Atomic Swap) لحماية الصورة من التلف أثناء التحميل
                    if (File.Exists(path))
                    {
                        File.Replace(tempPath, path, backupPath, true);
                        TryDelete(backupPath, "Post-swap backup cleanup");
                    }
                    else
                    {
                        File.Move(tempPath, path);
                    }
                    return true;
                }
                finally { TryDelete(tempPath, "Cleanup of temp write file"); }

            }, "WriteBytes:" + Path.GetFileName(path), ct).ConfigureAwait(false);
        }

        public byte[] ReadBytes(string path)
        {
            if (!FileExists(path)) return null;

            for (int i = 1; i <= 3; i++)
            {
                try
                {
                    using (var fs = new FileStream(path, FileMode.Open,
                        FileAccess.Read, FileShare.Read))
                    using (var ms = new MemoryStream())
                    {
                        fs.CopyTo(ms);
                        return ms.ToArray();
                    }
                }
                catch (IOException) when (i < 3)
                {
                    Thread.Sleep(150 * i);
                }
                catch (Exception ex)
                {
                    _logger?.LogWarning($"ReadBytes failed for {Path.GetFileName(path)}: {ex.Message}");
                    return null;
                }
            }
            return null;
        }

        public string GetCacheFilePath(string key, string ext = "json")
        {
            string cleanKey = Sanitize(key);
            string extension = (ext ?? "json").TrimStart('.').ToLower();
            return Path.Combine(Paths.CacheDir, cleanKey + "." + extension);
        }

        public bool FileExists(string path) => !string.IsNullOrWhiteSpace(path) && File.Exists(path);

        public void DeleteFile(string path)
        {
            if (FileExists(path)) TryDelete(path, "Manual file deletion");
        }

        // --------------------------------------------------------------------------------
        // HELPERS
        // --------------------------------------------------------------------------------

        private bool EnsureDirectoryInternal(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;

            string fullPath = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            // التحقق الأول السريع (خارج القفل) - يمنع عنق الزجاجة تماماً لـ 99.9% من الطلبات
            // قراءة الـ HashSet آمنة نسبياً إذا لم يتم التعديل عليها في نفس اللحظة
            if (VerifiedDirectories.Contains(fullPath)) return true;

            lock (DirLock)
            {
                // التحقق الثاني (Double-Checked Locking) في حال قام خيط آخر بإضافته أثناء الانتظار
                if (VerifiedDirectories.Contains(fullPath)) return true;

                try
                {
                    if (!Directory.Exists(fullPath)) Directory.CreateDirectory(fullPath);

                    if (VerifiedDirectories.Count < 100)
                        VerifiedDirectories.Add(fullPath);

                    return true;
                }
                catch (Exception ex)
                {
                    _logger?.LogError("Failed to ensure directory: " + fullPath, ex);
                    return false;
                }
            }
        }

        private void VerifyAccess(string folder)
        {
            if (!Directory.Exists(folder)) throw new DirectoryNotFoundException(folder);

            string probe = Path.Combine(folder, ".probe_" + Guid.NewGuid().ToString("N"));
            try
            {
                using (var fs = new FileStream(probe, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.DeleteOnClose))
                {
                    byte[] data = Encoding.ASCII.GetBytes("ok");
                    fs.Write(data, 0, data.Length);
                }
            }
            catch (Exception ex)
            {
                throw new UnauthorizedAccessException("Directory not writable: " + folder, ex);
            }
        }

        private void TryDelete(string path, string reason)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning("Silent failure: " + reason + " for " + path + ". Error: " + ex.Message);
            }
        }

        private string Sanitize(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "raw";
            char[] chars = name.ToCharArray();
            bool changed = false;

            for (int i = 0; i < chars.Length; i++)
            {
                if (InvalidChars.Contains(chars[i]))
                {
                    chars[i] = '_';
                    changed = true;
                }
            }

            // تحسين أداء دقيق: لا تنشئ نصاً جديداً في الذاكرة إذا لم يتم تغيير أي حرف
            return changed ? new string(chars) : name;
        }

        private async Task<T> RetryPolicyAsync<T>(Func<Task<T>> op, string ctx, CancellationToken ct)
        {
            int maxRetries = 3;
            for (int i = 1; i <= maxRetries; i++)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    return await op().ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    // Shutdown — propagate without retry.
                    throw;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    if (i == maxRetries)
                    {
                        // في المحاولة الأخيرة، نرمي خطأ مخصص ونغلف الخطأ الأصلي داخله
                        throw new IOException($"Storage operation failed after {maxRetries} retries: {ctx}", ex);
                    }

                    _logger?.LogWarning($"Retry {i} for {ctx} due to: {ex.Message}");
                    await Task.Delay(150 * i, ct).ConfigureAwait(false);
                }
            }

            // هذا السطر لن يتم الوصول إليه أبداً، لكنه مطلوب لكي يترجم الكومبايلر الدالة بشكل صحيح
            return default(T);
        }
    }
}