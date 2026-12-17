// BuildIdentity.cs — which build is running (#57).
// The commit is stamped into the assembly at BUILD time by the StampBuildCommit target in
// mbiXaddin.csproj, as an AssemblyMetadata attribute; it is never read from git at run time. A build
// without git stamps "unknown" and still succeeds. The orchestrator logs FormatLine(...) once per
// session, right after ">>> Core Orchestration: Starting <<<", at Debug.

using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace mbiXaddin.Core
{
    /// <summary>The build's commit and configuration, and the startup line that names them.</summary>
    public static class BuildIdentity
    {
        /// <summary>The AssemblyMetadata key the build target writes. Keep in step with mbiXaddin.csproj.</summary>
        public const string CommitMetadataKey = "mbi.Commit";

        /// <summary>What every field says when it cannot be known.</summary>
        public const string Unknown = "unknown";

        /// <summary>Git's default abbreviation length.</summary>
        private const int ShortLength = 7;

        // A full object name: SHA-1 (40) or SHA-256 (64) hex.
        private static readonly Regex FullSha = new Regex("^(?:[0-9a-f]{40}|[0-9a-f]{64})$", RegexOptions.CultureInvariant);

        /// <summary>The commit this assembly was built from, or <see cref="Unknown"/>.</summary>
        public static readonly string Commit = ResolveCommit(typeof(BuildIdentity).Assembly);

        /// <summary>The build configuration this assembly was compiled in.</summary>
        public static string Configuration
        {
            get
            {
#if DEBUG
                return "Debug";
#else
                return "Release";
#endif
            }
        }

        /// <summary>The line logged at startup for this assembly.</summary>
        public static string Line => FormatLine(Commit, Identity.Version, Configuration);

        /// <summary>
        /// Formats the startup line: short and full commit, version, configuration. A missing or invalid
        /// commit, and a blank version or configuration, read <see cref="Unknown"/>.
        /// </summary>
        public static string FormatLine(string commit, string version, string configuration)
        {
            string full = NormalizeCommit(commit);
            return "Build: commit " + ShortCommit(full) + " (" + full + ")"
                 + " | version " + OrUnknown(version)
                 + " | configuration " + OrUnknown(configuration);
        }

        /// <summary>A full hex object name, trimmed and lower-cased; anything else is <see cref="Unknown"/>.</summary>
        public static string NormalizeCommit(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return Unknown;
            string s = raw.Trim().ToLowerInvariant();
            return FullSha.IsMatch(s) ? s : Unknown;
        }

        /// <summary>Git's seven-character form of a full commit, or <see cref="Unknown"/>.</summary>
        public static string ShortCommit(string commit)
        {
            string full = NormalizeCommit(commit);
            return full == Unknown ? Unknown : full.Substring(0, ShortLength);
        }

        /// <summary>Reads the stamped commit from an assembly; <see cref="Unknown"/> if none or on failure.</summary>
        public static string ResolveCommit(Assembly assembly)
        {
            if (assembly == null) return Unknown;
            try
            {
                var stamp = assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                    .FirstOrDefault(a => a.Key == CommitMetadataKey);
                return NormalizeCommit(stamp?.Value);
            }
            catch (Exception ex)
            {
                // Read during type initialization, before the logger exists; trace instead.
                Debug.WriteLine($"[BuildIdentity] commit resolution failed: {ex}");
                return Unknown;
            }
        }

        private static string OrUnknown(string value)
            => string.IsNullOrWhiteSpace(value) ? Unknown : value.Trim();
    }
}
