using System;
using System.Collections.Generic;
using System.IO;
using System.Diagnostics;

namespace mbiXaddin.Core
{
    /// <summary>
    /// Directory initialization result — reports any failure to the caller instead of hiding it.
    /// </summary>
    public sealed class PathsInitResult
    {
        public bool CriticalOk { get; }
        public IReadOnlyList<string> Failures { get; }

        public PathsInitResult(bool criticalOk, List<string> failures)
        {
            CriticalOk = criticalOk;
            Failures = failures?.AsReadOnly() ?? (IReadOnlyList<string>)Array.Empty<string>();
        }
    }

    public static class Paths
    {
        private static readonly string Storage = Identity.StorageKey;
        private static readonly string Vendor = Identity.VendorKey;

        public static readonly string RoamingRoot =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Vendor, Storage);

        public static readonly string LocalRoot =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Vendor, Storage);

        public static readonly string DatabaseDir = Path.Combine(RoamingRoot, "Data");

        /// <summary>
        /// Each module's local files, <c>LocalRoot\Modules\&lt;id&gt;\window.json</c> (design 3.10), and beside those folders
        /// the web window's own, <c>LocalRoot\Modules\window.json</c>, which is no module's (#1969, 2.11).
        /// </summary>
        public static readonly string ModulesDir = Path.Combine(LocalRoot, "Modules");
        public static readonly string CacheDir = Path.Combine(LocalRoot, "Cache");
        public static readonly string LogsDir = Path.Combine(LocalRoot, "Logs");
        public static readonly string IconsDir = Path.Combine(LocalRoot, "Icons");

        /// <summary>
        /// Post-resize bitmaps, so a session does not decode and resize the same files again. Under
        /// CacheDir on purpose: everything here is REGENERATED from IconsDir, so losing it costs one
        /// slow start and nothing else — unlike IconsDir, which holds the only copy of the downloads.
        /// One subfolder per manifest version (see RenderCachePolicy) so invalidation is a whole-folder
        /// delete rather than a per-file sweep that can miss one.
        /// </summary>
        public static readonly string RenderCacheDir = Path.Combine(CacheDir, "Renders");

        /// <summary>
        /// Managed DATA assets — files the add-in needs but does not ship in the installer, fetched and
        /// version-tracked the same way icons are. Its own root, not a subfolder of Icons: the two have
        /// separate manifests and separate version lines so a data fix never triggers an icon re-check.
        /// </summary>
        public static readonly string AssetsDir = Path.Combine(LocalRoot, "Assets");
        public static readonly string SheetsDir = Path.Combine(LocalRoot, "Sheets");

        /// <summary>
        /// Root for downloaded document-library files (PDFs, etc.), organized into per-library / per-group
        /// sub-folders. Kept separate from SheetsDir (which holds downloaded spreadsheets) so the name
        /// reflects what it stores. License enforcement deletes a library's sub-folder here on downgrade.
        /// </summary>
        public static readonly string LibraryDir = Path.Combine(LocalRoot, "Library");

        /// <summary>
        /// Scratch folder for streamed source downloads (defect #7). Each source is streamed to a unique
        /// file here (peak memory = one HTTP buffer), then read back row-by-row into the atomic write. Files
        /// are deleted right after use (StagedSourceFile); a hard crash may leave one behind, so
        /// <see cref="SweepStagingDir"/> clears the whole folder once at startup.
        /// </summary>
        public static readonly string IngestStagingDir = Path.Combine(CacheDir, "Ingest");

        public static readonly string DatabaseFullPath =
            Path.Combine(DatabaseDir, $"{Identity.StorageKey}_Local.db");

        // ─── Directory classification by importance ───
        // Critical: their failure means the Add-in will not work correctly
        private static readonly string[] CriticalDirs = { DatabaseDir, LogsDir };

        // Optional: their failure is acceptable — the relevant service will handle the absence
        private static readonly string[] OptionalDirs = { CacheDir, IconsDir, AssetsDir, SheetsDir, LibraryDir, IngestStagingDir };

        /// <summary>
        /// Ensures all required application directories exist.
        /// Call this during Add-in startup.
        /// </summary>
        /// <returns>
        /// A result containing:
        /// - <see cref="PathsInitResult.CriticalOk"/>: were all critical directories created successfully?
        /// - <see cref="PathsInitResult.Failures"/>: a list of the directories that failed to be created (if any).
        /// </returns>
        public static PathsInitResult Initialize()
        {
            bool criticalOk = true;
            var failures = new List<string>();

            // 1. Critical directories — their failure is reported as a critical condition
            foreach (var dir in CriticalDirs)
            {
                if (!TryEnsureDirectory(dir, out string error))
                {
                    criticalOk = false;
                    failures.Add($"[CRITICAL] {dir} — {error}");
                }
            }

            // 2. Optional directories — their failure is only logged
            foreach (var dir in OptionalDirs)
            {
                if (!TryEnsureDirectory(dir, out string error))
                {
                    failures.Add($"[OPTIONAL] {dir} — {error}");
                }
            }

            // 3. Clear any staged-download files left by a previous session. Runs once at startup, before
            //    any ingestion writes here, so every file present is an orphan (defect #7 backstop for the
            //    StagedSourceFile disposer, which a hard crash could bypass).
            SweepStagingDir(IngestStagingDir);

            return new PathsInitResult(criticalOk, failures);
        }

        /// <summary>
        /// Best-effort deletion of every file in the ingestion staging folder. Never throws: a locked file
        /// is skipped and the rest are still cleared, so a single stuck file can't block startup. Extracted
        /// as a testable unit (takes the directory explicitly) — see Core.Tests.
        /// </summary>
        public static void SweepStagingDir(string dir)
        {
            if (string.IsNullOrEmpty(dir)) return;

            try
            {
                if (!Directory.Exists(dir)) return;

                foreach (var file in Directory.EnumerateFiles(dir))
                {
                    try
                    {
                        File.Delete(file);
                    }
                    catch (Exception ex)
                    {
                        // Leave this one for the next startup sweep; keep clearing the others. Log the type
                        // only (ex.Message can embed the user path — SanitizePath covers the file path).
                        Debug.WriteLine($"[Paths] Could not sweep '{SanitizePath(file)}': {ex.GetType().Name}");
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[Paths] Staging sweep failed for '{SanitizePath(dir)}': {ex.GetType().Name}");
            }
        }

        /// <summary>
        /// Attempts to create a directory while capturing any error.
        /// </summary>
        private static bool TryEnsureDirectory(string path, out string error)
        {
            error = null;
            try
            {
                if (!Directory.Exists(path))
                {
                    Directory.CreateDirectory(path);
                }
                return true;
            }
            catch (UnauthorizedAccessException ex)
            {
                error = $"Access denied: {ex.Message}";
                Debug.WriteLine($"[Paths] {error}");
                return false;
            }
            catch (IOException ex)
            {
                error = $"IO error: {ex.Message}";
                Debug.WriteLine($"[Paths] {error}");
                return false;
            }
            catch (Exception ex)
            {
                error = $"Unexpected: {ex.Message}";
                Debug.WriteLine($"[Paths] {error}");
                return false;
            }
        }

        /// <summary>
        /// Hides the user's path from text before it is written to the log.
        /// Prevents PII leakage — the username is embedded in the AppData path.
        ///
        /// Example:
        ///   "C:\Users\Muhammad\AppData\..." → "%USERPROFILE%\AppData\..."
        /// </summary>
        public static string SanitizePath(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;

            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(userProfile) &&
                path.StartsWith(userProfile, StringComparison.OrdinalIgnoreCase))
            {
                return "%USERPROFILE%" + path.Substring(userProfile.Length);
            }

            return path;
        }
    }
}