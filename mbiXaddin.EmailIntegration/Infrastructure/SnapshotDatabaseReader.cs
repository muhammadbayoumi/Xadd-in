using System;
using System.Data.SQLite;
using System.IO;
using mbiXaddin.EmailIntegration.Diagnostics;

namespace mbiXaddin.EmailIntegration.Infrastructure
{
    /// <summary>
    /// Reads a live database owned by another process (Chrome, Edge, WhatsApp) directly with an
    /// immutable SQLite connection — no temp staging — and falls back to a snapshot copy only
    /// when the direct open fails (e.g. the owner holds an OS-level exclusive lock).
    /// Immutable mode never takes locks and never writes, so the owning process is undisturbed.
    /// </summary>
    internal static class SnapshotDatabaseReader
    {
        public static void Read(string dbPath, Action<SQLiteConnection> read, IEmailIntegrationLogger logger, string source)
        {
            if (string.IsNullOrEmpty(dbPath) || !File.Exists(dbPath) || read == null) return;

            try
            {
                using (var conn = SqliteConnectionFactory.CreateReadOnly(dbPath))
                {
                    conn.Open();
                    read(conn);
                }
                return;
            }
            catch (Exception ex)
            {
                logger?.LogDebug($"[{source}] Direct read of '{dbPath}' failed ({ex.Message}); falling back to snapshot copy.", source);
            }

            TempFileProcessor.ProcessCopy(dbPath, temp =>
            {
                using (var conn = SqliteConnectionFactory.CreateReadOnly(temp))
                {
                    conn.Open();
                    read(conn);
                }
            }, secureDelete: true, logger, source);
        }

        /// <summary>
        /// Reads a binary file (Outlook RoamCache/OAB) directly with a shared read handle,
        /// falling back to a snapshot copy when the owner holds an exclusive lock.
        /// Returns null when the file cannot be read either way.
        /// </summary>
        public static byte[] ReadAllBytesWithFallback(string filePath, IEmailIntegrationLogger logger, string source)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return null;

            try
            {
                using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var memory = new MemoryStream())
                {
                    stream.CopyTo(memory);
                    return memory.ToArray();
                }
            }
            catch (Exception ex)
            {
                logger?.LogDebug($"[{source}] Direct read of '{filePath}' failed ({ex.Message}); falling back to snapshot copy.", source);
            }

            byte[] result = null;
            TempFileProcessor.ProcessCopy(filePath, temp =>
            {
                result = File.ReadAllBytes(temp);
            }, secureDelete: true, logger, source);
            return result;
        }
    }
}
