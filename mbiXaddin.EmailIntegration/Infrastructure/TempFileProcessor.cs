using System;
using System.IO;
using mbiXaddin.EmailIntegration.Diagnostics;

namespace mbiXaddin.EmailIntegration.Infrastructure
{
    /// <summary>
    /// Copies a locked or in-use file to a temporary location, runs a processing callback, and
    /// ensures the temporary copy is removed afterwards. Used by providers that read files owned
    /// by other processes (e.g. Chrome SQLite databases, Outlook RoamCache).
    /// </summary>
    internal static class TempFileProcessor
    {
        public static void ProcessCopy(
            string sourcePath,
            Action<string> process,
            bool secureDelete,
            IEmailIntegrationLogger logger,
            string source)
        {
            if (string.IsNullOrEmpty(sourcePath)) return;
            if (!File.Exists(sourcePath)) return;

            string temp = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            if (!FileCopyHelper.Clone(sourcePath, temp, logger, source)) return;

            try
            {
                process(temp);
            }
            catch (Exception ex)
            {
                logger?.LogError($"[{source}] Failed to process temp copy of '{sourcePath}'", ex, source);
            }
            finally
            {
                Cleanup(temp, secureDelete, logger, source);
            }
        }

        private static void Cleanup(string temp, bool secureDelete, IEmailIntegrationLogger logger, string source)
        {
            try
            {
                if (secureDelete && File.Exists(temp))
                {
                    // Overwrite the ENTIRE file before deletion. The previous implementation
                    // only wiped the first 4 KB, which left multi-MB browser database snapshots
                    // recoverable from disk after "secure" deletion.
                    long length = new FileInfo(temp).Length;
                    byte[] zeros = new byte[65536];
                    using (var stream = new FileStream(temp, FileMode.Open, FileAccess.Write, FileShare.None))
                    {
                        long remaining = length;
                        while (remaining > 0)
                        {
                            int chunk = (int)Math.Min(zeros.Length, remaining);
                            stream.Write(zeros, 0, chunk);
                            remaining -= chunk;
                        }
                        stream.Flush(flushToDisk: true);
                    }
                }
                if (File.Exists(temp)) File.Delete(temp);
            }
            catch (Exception ex)
            {
                logger?.LogDebug($"[{source}] Temp cleanup failed: {ex.Message}", source);
            }
        }
    }
}
