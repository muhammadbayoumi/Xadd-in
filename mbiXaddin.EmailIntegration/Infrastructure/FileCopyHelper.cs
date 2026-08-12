using System;
using System.Runtime.InteropServices;
using mbiXaddin.EmailIntegration.Configuration;
using mbiXaddin.EmailIntegration.Diagnostics;

namespace mbiXaddin.EmailIntegration.Infrastructure
{
    /// <summary>
    /// Safely clone a locked file (e.g. an open SQLite database) so it can be read without
    /// disturbing the owner. Uses CopyFileEx with a canceller.
    /// </summary>
    public static class FileCopyHelper
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CopyFileEx(
            string lpExistingFileName,
            string lpNewFileName,
            IntPtr lpProgressRoutine,
            IntPtr lpData,
            ref bool pbCancel,
            uint dwCopyFlags);

        public static bool Clone(string sourcePath, string destinationPath, IEmailIntegrationLogger logger, string source)
        {
            try
            {
                bool cancel = false;
                return CopyFileEx(sourcePath, destinationPath, IntPtr.Zero, IntPtr.Zero, ref cancel, 0);
            }
            catch (Exception ex)
            {
                logger?.LogError($"[{source}] FileCopyHelper failed for '{sourcePath}'", ex, source);
                return false;
            }
        }
    }
}
