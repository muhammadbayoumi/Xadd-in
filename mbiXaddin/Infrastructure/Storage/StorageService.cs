using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using mbiXaddin.Core;
using mbiXaddin.Core.Logging;

namespace mbiXaddin.Infrastructure.Storage
{
    public interface IStorageService
    {
        bool IsOperational { get; }

        /// <summary>
        /// Initialize the storage system.
        /// Receives the result of <see cref="Paths.Initialize"/> to avoid recreating directories.
        /// If not passed (null), it creates the directories itself as a fallback.
        /// </summary>
        void Initialize(PathsInitResult pathsResult = null);

        Task WriteTextAsync(string path, string content, CancellationToken ct = default);
        Task<string> ReadTextAsync(string path, CancellationToken ct = default);

        Task<bool> WriteBytesAsync(string path, byte[] content, CancellationToken ct = default);
        byte[] ReadBytes(string path);

        string GetCacheFilePath(string key, string extension = "json");
        bool FileExists(string path);
        void DeleteFile(string path);
    }

    public sealed class StorageService : IStorageService
    {
        private readonly ILoggerService _logger;

        // ── Fix #2: ConcurrentDictionary instead of HashSet for thread safety ──
        // HashSet is not thread-safe for reads during writes — ConcurrentDictionary solves this.
        private static readonly ConcurrentDictionary<string, bool> VerifiedDirectories
            = new ConcurrentDictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        private static readonly object DirLock = new object();
        private static readonly Encoding Utf8NoBom = new UTF8Encoding(false);
        private static readonly char[] InvalidChars = Path.GetInvalidFileNameChars();

        public bool IsOperational { get; private set; }

        public StorageService(ILoggerService logger) => _logger = logger;

        // ══════════════════════════════════════════════════════════════
        // Fix #1: Initialization receives PathsInitResult — no duplicate directory creation
        // ══════════════════════════════════════════════════════════════

        public void Initialize(PathsInitResult pathsResult = null)
        {
            try
            {
                // 1. If the Paths result is not passed, create it as a fallback
                //    (only happens if someone called Initialize without passing one — defensive guard)
                if (pathsResult == null)
                {
                    pathsResult = Paths.Initialize();
                }

                // 2. Check the critical directories result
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

                // 3. Log any optional (non-critical) failure
                foreach (var failure in pathsResult.Failures)
                {
                    _logger?.LogWarning($"Non-critical directory issue: {failure}", "Storage");
                }

                // 4. Verify write permissions (Write-test)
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

        /// <summary>
        /// Writes bytes atomically. Returns TRUE only if the bytes reached disk.
        ///
        /// <para>
        /// This returned <c>Task</c> and the guard below returned early in silence, so a caller could not
        /// tell "written" from "storage is disabled". IconService did exactly that: it awaited, then
        /// counted a download, evicted the RAM cache, and let the manifest version advance — so on a
        /// machine with a full disk or denied permissions the NEXT session believed icons were on disk
        /// that had never been written. The retry policy already produced this bool; two layers were
        /// dropping it on the floor.
        /// </para>
        /// </summary>
        public async Task<bool> WriteBytesAsync(string path, byte[] content, CancellationToken ct = default)
        {
            if (!IsOperational || string.IsNullOrWhiteSpace(path) || content == null || content.Length == 0)
            {
                _logger?.LogWarning(
                    $"WriteBytes refused for '{Paths.SanitizePath(path)}': " +
                    (IsOperational ? "empty path or content." : "storage is not operational."), "Storage");
                return false;
            }

            return await AtomicWriteAsync(path, async (tempPath, token) =>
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
        // Fix #3: Atomic Write — one pattern instead of duplication across WriteText and WriteBytes
        // ══════════════════════════════════════════════════════════════

        /// <summary>
        /// Atomic write: writes to a temporary file, then swaps it with the original.
        /// Protects against data loss during a power outage or antivirus interference.
        /// </summary>
        /// <param name="targetPath">The final path of the file.</param>
        /// <param name="writeAction">A function that writes the content to the temporary path.</param>
        /// <param name="context">Description of the operation for the log.</param>
        /// <param name="ct">The cancellation token.</param>
        /// <summary>
        /// Returns TRUE only when the temp file was written AND swapped into place. The bool comes
        /// straight from RetryPolicyAsync, which has always produced it — this signature used to be
        /// <c>Task</c>, which discarded it before any caller could see it.
        /// </summary>
        private async Task<bool> AtomicWriteAsync(
            string targetPath,
            Func<string, CancellationToken, Task> writeAction,
            string context,
            CancellationToken ct)
        {
            string tempPath = targetPath + ".tmp";
            string backupPath = targetPath + ".bak";

            return await RetryPolicyAsync(async () =>
            {
                ct.ThrowIfCancellationRequested();
                EnsureDirectoryInternal(Path.GetDirectoryName(targetPath));

                try
                {
                    // 1. Write the content to a temporary file
                    await writeAction(tempPath, ct).ConfigureAwait(false);

                    ct.ThrowIfCancellationRequested();

                    // 2. Atomic swap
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
        /// Fix #2: ConcurrentDictionary allows safe reads outside the lock.
        /// The lock is still required for the actual creation operation (Directory.CreateDirectory).
        /// </summary>
        private bool EnsureDirectoryInternal(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;

            string fullPath = Path.GetFullPath(path)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            // Safe read — ConcurrentDictionary.ContainsKey is thread-safe
            if (VerifiedDirectories.ContainsKey(fullPath)) return true;

            lock (DirLock)
            {
                // Double-Checked Locking — now safe with ConcurrentDictionary
                if (VerifiedDirectories.ContainsKey(fullPath)) return true;

                try
                {
                    if (!Directory.Exists(fullPath))
                        Directory.CreateDirectory(fullPath);

                    // Upper bound to prevent a memory leak in abnormal cases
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