using System;
using System.Data.SQLite;
using System.IO;
using System.Text;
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

        private static readonly byte[] SqliteHeader = Encoding.ASCII.GetBytes("SQLite format 3\0");

        /// <summary>
        /// Cheap probe for the SQLite file header. WhatsApp Desktop (current Rust client)
        /// encrypts its local databases, so they fail this check and can be skipped with a
        /// clear log entry instead of producing swallowed SQLite errors per table.
        /// Returns true when the file cannot be read at all, so the normal path reports it.
        /// </summary>
        public static bool LooksLikeSqlite(string path, IEmailIntegrationLogger logger, string source)
        {
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    var header = new byte[16];
                    int read = stream.Read(header, 0, header.Length);
                    if (read < SqliteHeader.Length) return false;
                    for (int i = 0; i < SqliteHeader.Length; i++)
                        if (header[i] != SqliteHeader[i]) return false;
                    return true;
                }
            }
            catch (Exception ex)
            {
                logger?.LogDebug($"[{source}] Could not probe '{path}' header ({ex.Message}); will attempt to read it anyway.", source);
                return true;
            }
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
