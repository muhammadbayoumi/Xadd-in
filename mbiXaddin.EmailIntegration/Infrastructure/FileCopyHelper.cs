using System;
using System.IO;
using mbiXaddin.EmailIntegration.Diagnostics;

namespace mbiXaddin.EmailIntegration.Infrastructure
{
    /// <summary>
    /// Safely clone a locked file (e.g. an open SQLite database) so it can be read without
    /// disturbing the owner. Uses a resilient stream copy with <see cref="FileShare.ReadWrite"/>
    /// and a small retry so a transient lock from Chrome/Outlook does not produce a corrupt
    /// copy that crashes the SQLite reader.
    /// </summary>
    public static class FileCopyHelper
    {
        private const int BufferSize = 81920;
        private const int MaxRetries = 3;

        public static bool Clone(string sourcePath, string destinationPath, IEmailIntegrationLogger logger, string source)
        {
            for (int attempt = 0; attempt < MaxRetries; attempt++)
            {
                try
                {
                    using (var sourceStream = new FileStream(
                        sourcePath,
                        FileMode.Open,
                        FileAccess.Read,
                        FileShare.ReadWrite,
                        BufferSize,
                        FileOptions.SequentialScan))
                    using (var destinationStream = new FileStream(
                        destinationPath,
                        FileMode.Create,
                        FileAccess.Write,
                        FileShare.None,
                        BufferSize,
                        FileOptions.SequentialScan))
                    {
                        sourceStream.CopyTo(destinationStream);
                    }
                    return true;
                }
                catch (IOException ioEx) when (attempt < MaxRetries - 1)
                {
                    logger?.LogDebug($"[{source}] File copy attempt {attempt + 1} failed for '{sourcePath}': {ioEx.Message}; retrying...", source);
                    System.Threading.Thread.Sleep(50 * (attempt + 1));
                }
                catch (Exception ex)
                {
                    logger?.LogError($"[{source}] FileCopyHelper failed for '{sourcePath}'", ex, source);
                    return false;
                }
            }
            return false;
        }
    }
}
