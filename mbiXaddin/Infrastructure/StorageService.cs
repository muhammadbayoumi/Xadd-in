using System;
using System.Collections.Concurrent;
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
        bool IsOperational { get; }

        /// <summary>
        /// تهيئة نظام التخزين.
        /// يستقبل نتيجة <see cref="Paths.Initialize"/> لتجنب تكرار إنشاء المجلدات.
        /// إذا لم تُمرَّر (null)، يُنشئ المجلدات بنفسه كـ fallback.
        /// </summary>
        void Initialize(PathsInitResult pathsResult = null);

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

        // ── إصلاح #2: ConcurrentDictionary بدل HashSet لسلامة الخيوط ──
        // HashSet ليس thread-safe للقراءة أثناء الكتابة — ConcurrentDictionary يحل هذا.
        private static readonly ConcurrentDictionary<string, bool> VerifiedDirectories
            = new ConcurrentDictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        private static readonly object DirLock = new object();
        private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);
        private static readonly char[] InvalidChars = Path.GetInvalidFileNameChars();

        public bool IsOperational { get; private set; }

        public StorageService(ILoggerService logger) => _logger = logger;

        // ══════════════════════════════════════════════════════════════
        // إصلاح #1: التهيئة تستقبل PathsInitResult — لا تكرار لإنشاء المجلدات
        // ══════════════════════════════════════════════════════════════

        public void Initialize(PathsInitResult pathsResult = null)
        {
            try
            {
                // 1. إذا لم تُمرّر نتيجة Paths، أنشئها كـ fallback
                //    (يحدث فقط لو أحد استدعى Initialize بدون تمرير — حماية defensively)
                if (pathsResult == null)
                {
                    pathsResult = Paths.Initialize();
                }

                // 2. فحص نتيجة المجلدات الحرجة
                if (!pathsResult.CriticalOk)
                {
                    foreach (var failure in pathsResult.Failures)
                    {
                        _logger?.LogCritical($"Directory failure: {failure}", null, "Storage");
                    }

                    _logger?.LogCritical(
                        "Critical directories failed to initialize. Storage system disabled.", null, "Storage");
                    IsOperational = false;
                    return;
                }

                // 3. تسجيل أي فشل اختياري (غير حرج)
                foreach (var failure in pathsResult.Failures)
                {
                    _logger?.LogWarning($"Non-critical directory issue: {failure}", "Storage");
                }

                // 4. التحقق من صلاحيات الكتابة (Write-test)
                VerifyAccess(Paths.LocalRoot);
                VerifyAccess(Paths.RoamingRoot);

                IsOperational = true;
                _logger?.LogInfo("Storage system initialized successfully.", "Storage");
            }
            catch (UnauthorizedAccessException ex)
            {
                _logger?.LogCritical(
                    "Storage directories are not writable. Add-in functionality will be limited.", ex, "Storage");
                IsOperational = false;
            }
            catch (Exception ex)
            {
                _logger?.LogCritical(
                    "Storage system failed to start. Add-in functionality will be limited.", ex, "Storage");
                IsOperational = false;
            }
        }

        // ══════════════════════════════════════════════════════════════
        // Public API
        // ══════════════════════════════════════════════════════════════

        public async Task WriteTextAsync(string path, string content, CancellationToken ct = default)
        {
            if (!IsOperational || string.IsNullOrWhiteSpace(path) || content == null) return;

            await AtomicWriteAsync(path, async (tempPath, token) =>
            {
                using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write,
                    FileShare.None, 4096, FileOptions.Asynchronous))
                using (var writer = new StreamWriter(fs, Utf8NoBom))
                {
                    token.ThrowIfCancellationRequested();
                    await writer.WriteAsync(content).ConfigureAwait(false);
                    await writer.FlushAsync().ConfigureAwait(false);
                }
            }, "Write:" + Path.GetFileName(path), ct).ConfigureAwait(false);
        }

        public async Task<string> ReadTextAsync(string path, CancellationToken ct = default)
        {
            if (!FileExists(path)) return null;

            return await RetryPolicyAsync(async () =>
            {
                ct.ThrowIfCancellationRequested();
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite, 4096, FileOptions.Asynchronous))
                using (var reader = new StreamReader(fs, Utf8NoBom, true))
                {
                    return await reader.ReadToEndAsync().ConfigureAwait(false);
                }
            }, "Read:" + Path.GetFileName(path), ct).ConfigureAwait(false);
        }

        public async Task WriteBytesAsync(string path, byte[] content, CancellationToken ct = default)
        {
            if (!IsOperational || string.IsNullOrWhiteSpace(path) || content == null || content.Length == 0) return;

            await AtomicWriteAsync(path, async (tempPath, token) =>
            {
                using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write,
                    FileShare.None, 4096, FileOptions.Asynchronous))
                {
                    await fs.WriteAsync(content, 0, content.Length, token).ConfigureAwait(false);
                    await fs.FlushAsync(token).ConfigureAwait(false);
                }
            }, "WriteBytes:" + Path.GetFileName(path), ct).ConfigureAwait(false);
        }

        public byte[] ReadBytes(string path)
        {
            if (!FileExists(path)) return null;

            for (int i = 1; i <= 3; i++)
            {
                try
                {
                    using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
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
                    _logger?.LogWarning($"ReadBytes failed for {Path.GetFileName(path)}: {ex.Message}", "Storage");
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

        // ══════════════════════════════════════════════════════════════
        // إصلاح #3: Atomic Write — نمط واحد بدل تكرار في WriteText و WriteBytes
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// كتابة ذرّية (Atomic Write): يكتب في ملف مؤقت ثم يبدّله مع الأصلي.
        /// يحمي من فقدان البيانات عند انقطاع الكهرباء أو تدخل الأنتي-فيروس.
        /// </summary>
        /// <param name="targetPath">المسار النهائي للملف.</param>
        /// <param name="writeAction">دالة تكتب المحتوى في المسار المؤقت.</param>
        /// <param name="context">وصف العملية للوج.</param>
        /// <param name="ct">رمز الإلغاء.</param>
        private async Task AtomicWriteAsync(
            string targetPath,
            Func<string, CancellationToken, Task> writeAction,
            string context,
            CancellationToken ct)
        {
            string tempPath = targetPath + ".tmp";
            string backupPath = targetPath + ".bak";

            await RetryPolicyAsync(async () =>
            {
                ct.ThrowIfCancellationRequested();
                EnsureDirectoryInternal(Path.GetDirectoryName(targetPath));

                try
                {
                    // 1. كتابة المحتوى في ملف مؤقت
                    await writeAction(tempPath, ct).ConfigureAwait(false);

                    ct.ThrowIfCancellationRequested();

                    // 2. التبديل الذري (Atomic Swap)
                    if (File.Exists(targetPath))
                    {
                        File.Replace(tempPath, targetPath, backupPath, true);
                        TryDelete(backupPath, "Post-swap backup cleanup");
                    }
                    else
                    {
                        File.Move(tempPath, targetPath);
                    }
                    return true;
                }
                finally
                {
                    TryDelete(tempPath, "Cleanup of temp write file");
                }
            }, context, ct).ConfigureAwait(false);
        }

        // ══════════════════════════════════════════════════════════════
        // Helpers
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// إصلاح #2: ConcurrentDictionary يسمح بالقراءة الآمنة خارج القفل.
        /// القفل لا يزال مطلوب لعملية الإنشاء الفعلية (Directory.CreateDirectory).
        /// </summary>
        private bool EnsureDirectoryInternal(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;

            string fullPath = Path.GetFullPath(path)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            // قراءة آمنة — ConcurrentDictionary.ContainsKey هو thread-safe
            if (VerifiedDirectories.ContainsKey(fullPath)) return true;

            lock (DirLock)
            {
                // Double-Checked Locking — آمن الآن مع ConcurrentDictionary
                if (VerifiedDirectories.ContainsKey(fullPath)) return true;

                try
                {
                    if (!Directory.Exists(fullPath))
                        Directory.CreateDirectory(fullPath);

                    // حد أعلى لمنع تسرب الذاكرة في حالات شاذة
                    if (VerifiedDirectories.Count < 100)
                        VerifiedDirectories.TryAdd(fullPath, true);

                    return true;
                }
                catch (Exception ex)
                {
                    _logger?.LogError("Failed to ensure directory: " + fullPath, ex, "Storage");
                    return false;
                }
            }
        }

        private void VerifyAccess(string folder)
        {
            if (!Directory.Exists(folder))
                throw new DirectoryNotFoundException("Required directory missing: " + folder);

            string probe = Path.Combine(folder, ".probe_" + Guid.NewGuid().ToString("N"));
            try
            {
                using (var fs = new FileStream(probe, FileMode.Create, FileAccess.Write,
                    FileShare.None, 4096, FileOptions.DeleteOnClose))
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
                _logger?.LogWarning($"Silent failure: {reason} for {path}. Error: {ex.Message}", "Storage");
            }
        }

        private string Sanitize(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "raw";
            char[] chars = name.ToCharArray();
            bool changed = false;

            for (int i = 0; i < chars.Length; i++)
            {
                if (Array.IndexOf(InvalidChars, chars[i]) >= 0)
                {
                    chars[i] = '_';
                    changed = true;
                }
            }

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
                    throw;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    if (i == maxRetries)
                    {
                        throw new IOException($"Storage operation failed after {maxRetries} retries: {ctx}", ex);
                    }

                    _logger?.LogWarning($"Retry {i} for {ctx} due to: {ex.Message}", "Storage");
                    await Task.Delay(150 * i, ct).ConfigureAwait(false);
                }
            }

            return default(T);
        }
    }
}