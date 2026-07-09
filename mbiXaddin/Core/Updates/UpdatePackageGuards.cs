// UpdatePackageGuards.cs — pure integrity guards for the downloaded update package (review 12A):
//   * SafeZipPath      — ZipSlip protection: is an archive entry confined to the target directory?
//   * HashVerification — SHA-256 checksum policy: is verification skipped, and does it match?
// No I/O — the caller (UpdateService) owns the actual ZIP/file access; these answer the decisions,
// so they are unit-testable in the net8 test projects via source-linking.

using System;
using System.IO;

namespace mbiXaddin.Core.Updates
{
    /// <summary>ZipSlip guard: confirms an archive entry resolves inside the extraction target.</summary>
    public static class SafeZipPath
    {
        /// <summary>
        /// True if <paramref name="entryFullName"/> (an archive entry path) resolves to a location
        /// inside <paramref name="targetDir"/>. The out param carries the resolved absolute path so
        /// the caller can extract to it without recomputing.
        /// </summary>
        public static bool IsWithinTarget(string targetDir, string entryFullName, out string resolvedFullPath)
        {
            string safeRoot = Path.GetFullPath(targetDir);
            if (!safeRoot.EndsWith(Path.DirectorySeparatorChar.ToString()))
                safeRoot += Path.DirectorySeparatorChar;

            resolvedFullPath = Path.GetFullPath(Path.Combine(targetDir, entryFullName));
            return resolvedFullPath.StartsWith(safeRoot, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>SHA-256 checksum policy for the downloaded package.</summary>
    public static class HashVerification
    {
        /// <summary>
        /// True when verification is deliberately skipped: the server sent no checksum, or the
        /// sentinel "SKIP"/"NONE". (Kept as-is per review decision 3C; the caller logs it.)
        /// </summary>
        public static bool IsSkipped(string expected)
            => string.IsNullOrWhiteSpace(expected)
               || expected.Equals("SKIP", StringComparison.OrdinalIgnoreCase)
               || expected.Equals("NONE", StringComparison.OrdinalIgnoreCase);

        /// <summary>Case-insensitive, whitespace-trimmed comparison of the expected vs actual hex digest.</summary>
        public static bool Matches(string expected, string actual)
            => !string.IsNullOrWhiteSpace(expected)
               && !string.IsNullOrWhiteSpace(actual)
               && string.Equals(expected.Trim(), actual.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
