using System;
using System.Data.SQLite;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;

namespace mbiXaddin.EmailIntegration.Infrastructure
{
    /// <summary>
    /// Copies the correct SQLite.Interop.dll next to the shadow-copied System.Data.SQLite
    /// assembly. VSTO/Office shadow-copies managed assemblies into AppData\Local\assembly\dl3\...
    /// but does not copy the native x86/x64 interop folders, causing BadImageFormatException.
    /// </summary>
    public static class SQLiteInteropDeployer
    {
        private static int _deployed;

        /// <summary>
        /// Ensures SQLite.Interop.dll is present in the same directory as the loaded
        /// System.Data.SQLite assembly, including the x86/x64 subfolder it searches.
        /// Safe to call repeatedly; only runs once per AppDomain.
        /// </summary>
        public static void EnsureInteropPresent()
        {
            if (Interlocked.Exchange(ref _deployed, 1) != 0)
                return;

            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                if (string.IsNullOrWhiteSpace(baseDir))
                    return;

                Assembly sqliteAssembly = typeof(SQLiteConnection).Assembly;
                string targetDir = Path.GetDirectoryName(sqliteAssembly.Location);
                if (string.IsNullOrWhiteSpace(targetDir))
                    return;

                // Same location means no shadow-copy; nothing to fix.
                if (string.Equals(Path.GetFullPath(baseDir), Path.GetFullPath(targetDir), StringComparison.OrdinalIgnoreCase))
                    return;

                string bitDir = Environment.Is64BitProcess ? "x64" : "x86";

                // Copy the matching bitness into the x86/x64 subfolder.
                CopyIfNeeded(
                    Path.Combine(baseDir, bitDir, "SQLite.Interop.dll"),
                    Path.Combine(targetDir, bitDir, "SQLite.Interop.dll"));

                // Also copy into the same directory as System.Data.SQLite itself, which the
                // loader checks as a fallback.
                CopyIfNeeded(
                    Path.Combine(baseDir, bitDir, "SQLite.Interop.dll"),
                    Path.Combine(targetDir, "SQLite.Interop.dll"));

                // Copy the opposite bitness too, in case the loader probes the other folder.
                string otherBitDir = Environment.Is64BitProcess ? "x86" : "x64";
                CopyIfNeeded(
                    Path.Combine(baseDir, otherBitDir, "SQLite.Interop.dll"),
                    Path.Combine(targetDir, otherBitDir, "SQLite.Interop.dll"));
            }
            catch (Exception ex)
            {
                // Deployment is best-effort. If it fails, the native loader may still fail,
                // but we must not crash the add-in during setup. Always log the reason.
                Trace.WriteLine($"[SQLiteInteropDeployer] Deployment failed: {ex}");
            }
        }

        private static void CopyIfNeeded(string sourcePath, string destinationPath)
        {
            try
            {
                if (!File.Exists(sourcePath))
                {
                    Trace.WriteLine($"[SQLiteInteropDeployer] Source interop not found: {sourcePath}");
                    return;
                }

                string destDir = Path.GetDirectoryName(destinationPath);
                if (!string.IsNullOrWhiteSpace(destDir) && !Directory.Exists(destDir))
                    Directory.CreateDirectory(destDir);

                if (File.Exists(destinationPath))
                    return;

                File.Copy(sourcePath, destinationPath);
                Trace.WriteLine($"[SQLiteInteropDeployer] Copied {sourcePath} -> {destinationPath}");
            }
            catch (Exception ex)
            {
                // Ignore individual copy failures; keep trying the other locations.
                Trace.WriteLine($"[SQLiteInteropDeployer] Failed to copy {sourcePath} -> {destinationPath}: {ex.Message}");
            }
        }
    }
}
