using System;
using System.IO;

namespace mbiXaddin.Infrastructure.Icon
{
    // ════════════════════════════════════════════════════════════════════════════
    // Decision 1-A — path-traversal defense for icon downloads.
    //
    // The icon manifest (icons_map.json) is fetched from a remote endpoint. Its FileName values
    // were previously fed straight into Path.Combine(Paths.IconsDir, fileName) with no sanitization,
    // so a compromised/MITM'd manifest containing "..\..\..\evil.xll" could write OUTSIDE the icons
    // directory (arbitrary-file-write → potential auto-loaded add-in). This guard confines every
    // resolved path strictly inside the icons directory.
    //
    // Pure and dependency-free (System.IO only) so it is unit-tested under net8 like the rest of the
    // linkable icon code.
    // ════════════════════════════════════════════════════════════════════════════
    public static class IconPathGuard
    {
        /// <summary>
        /// Resolves <paramref name="fileName"/> (a manifest-supplied, relative icon path that MAY
        /// contain subfolders) against <paramref name="baseDir"/>, returning the absolute path ONLY
        /// when it stays strictly inside <paramref name="baseDir"/>. Rejects rooted/UNC names,
        /// traversal ("..") that escapes the base, and paths with invalid characters.
        /// </summary>
        /// <returns>true and sets <paramref name="fullPath"/> when safe; false otherwise.</returns>
        public static bool TryResolveWithin(string baseDir, string fileName, out string fullPath)
        {
            fullPath = null;

            if (string.IsNullOrWhiteSpace(baseDir) || string.IsNullOrWhiteSpace(fileName))
                return false;

            // A legitimate icon filename is always RELATIVE to the icons directory. An absolute or
            // UNC path ("C:\...", "\\server\share", "/etc/...") is never valid and is the classic
            // escape vector, so reject it before doing anything else.
            if (Path.IsPathRooted(fileName))
                return false;

            string baseFull;
            string combined;
            try
            {
                baseFull = Path.GetFullPath(baseDir);
                combined = Path.GetFullPath(Path.Combine(baseFull, fileName));
            }
            catch (Exception)
            {
                // ArgumentException/NotSupportedException/PathTooLongException from invalid chars or
                // an over-long path — treat as unsafe rather than throwing into the download loop.
                return false;
            }

            // Compare against the base dir WITH a trailing separator so a prefix match cannot slip
            // through to a sibling directory (e.g. "...\Icons" must not match "...\Icons_evil").
            char sep = Path.DirectorySeparatorChar;
            string baseWithSep = baseFull.EndsWith(sep.ToString(), StringComparison.Ordinal)
                ? baseFull
                : baseFull + sep;

            // Windows file system is case-insensitive; compare accordingly.
            if (!combined.StartsWith(baseWithSep, StringComparison.OrdinalIgnoreCase))
                return false;

            fullPath = combined;
            return true;
        }
    }
}
