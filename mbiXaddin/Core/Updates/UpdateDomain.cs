// UpdateDomain.cs — the pure, dependency-free (System-only) core of the Update feature, consolidated
// into one file (was UpdatePolicy / UpdateAvailability / UpdatePackageGuards / UpdateStatus).
// Its one reference outside System is Identity (Core/Identity.cs, itself System-only), which PurgeRules
// matches on: a test project that links this file links Identity.cs beside it.
//
// Kept separate from UpdateService / UpdateCommand ON PURPOSE: these types must stay free of
// VSTO / WinForms / COM / Newtonsoft dependencies so the net8 test projects can file-link them
// (the source-linking pattern). That is the reason this file is not merged into the service/command,
// not "reuse across modules".
//
// Contents:
//   * UpdateStatus       — the Update lane's status enum (namespace mbiXaddin.Core, like IconSyncStatus).
//   * UpdatePolicy       — version-compare + required classification, with a malformed-version guard.
//   * BackgroundUpdatePolicy — eligibility for unattended download of an available release.
//   * UpdateAvailability — immutable carrier passed to IAddinState.SetUpdateResult.
//   * SafeZipPath        — ZipSlip confinement check.
//   * HashVerification   — mandatory SHA-256 validation.
//   * PurgeRules         — legacy registry matching rules, isolated from the updater.

using System;
using System.IO;
using mbiXaddin.Core.Updates;

namespace mbiXaddin.Core
{
    public interface IUpdateState
    {
        void SetUpdateStatus(UpdateStatus status);
        void SetUpdateResult(UpdateAvailability info, UpdateStatus status = UpdateStatus.UpdateAvailable);
        void SetUpdateError(string error);
    }

    // UpToDate: a live check genuinely SUCCEEDED and found no newer version. Kept distinct from Idle,
    // which now means "not verified this session" (never checked, server unreachable, version
    // unresolved, or a reset) — so the button never claims "Up to Date" without a real verification.
    // RequirementWithdrawn is a cached decision from a peer. It clears a stale
    // mandate without claiming a live check succeeded or authorizing a download.
    public enum UpdateStatus { Idle, Checking, UpdateAvailable, Installing, Error, RestartRequired, UpToDate, BackgroundReady, RequirementWithdrawn }
}

namespace mbiXaddin.Core.Updates
{
    // ══════════════════════════════════════════════════════════════════════════════════════════════
    // Update decision (2A + 6A). Required updates lock the UI. Background staging is a separate
    // decision for optional updates. The legacy isSilentPatch field remains ignored.
    // ══════════════════════════════════════════════════════════════════════════════════════════════

    /// <summary>The three possible outcomes of a version check.</summary>
    public enum UpdateDecisionKind
    {
        /// <summary>A newer version is available.</summary>
        UpdateAvailable,

        /// <summary>The server was reached and reported no newer version.</summary>
        UpToDate,

        /// <summary>Inputs could not be trusted (local unresolved, or a malformed server version).</summary>
        Invalid
    }

    /// <summary>
    /// Immutable result of <see cref="UpdatePolicy.Decide"/>. For <see cref="UpdateDecisionKind.UpdateAvailable"/>
    /// the required flag is carried; for <see cref="UpdateDecisionKind.Invalid"/> <see cref="Reason"/>
    /// explains why (for logging).
    /// </summary>
    public sealed class UpdateDecision
    {
        public UpdateDecisionKind Kind { get; }
        public bool IsRequired { get; }

        /// <summary>Human-readable reason for an <see cref="UpdateDecisionKind.Invalid"/> decision; otherwise null.</summary>
        public string Reason { get; }

        private UpdateDecision(UpdateDecisionKind kind, bool isRequired, string reason)
        {
            Kind = kind;
            IsRequired = isRequired;
            Reason = reason;
        }

        internal static UpdateDecision Available(bool isRequired)
            => new UpdateDecision(UpdateDecisionKind.UpdateAvailable, isRequired, null);

        internal static UpdateDecision UpToDate()
            => new UpdateDecision(UpdateDecisionKind.UpToDate, false, null);

        internal static UpdateDecision Invalid(string reason)
            => new UpdateDecision(UpdateDecisionKind.Invalid, false, reason);
    }

    /// <summary>
    /// Pure decision core for the update check. No I/O — the caller (UpdateService) owns the network
    /// fetch, logging, and state mutation; this only answers "given these versions and the required
    /// flag, what should happen?".
    /// </summary>
    public static class UpdatePolicy
    {
        /// <summary>Sentinel meaning the local version could not be resolved (mirrors Identity.UnknownVersion).</summary>
        private static readonly Version Unresolved = new Version(0, 0, 0, 0);

        /// <summary>Decides the update outcome from the local/remote versions and the required flag.</summary>
        public static UpdateDecision Decide(string localVersion, string remoteVersion, bool isRequired)
        {
            // A zeroed / unparseable local version is the Identity.UnknownVersion sentinel: treat as
            // "unknown" instead of "very old" (which would force a spurious update).
            if (!Version.TryParse(localVersion, out var local) || local == Unresolved)
                return UpdateDecision.Invalid("Local version unresolved.");

            // 6A: a malformed server version must NOT silently fall through to "up to date"
            // (null > local == false). Surface it as an invalid check instead.
            if (!Version.TryParse(remoteVersion, out var remote))
                return UpdateDecision.Invalid("Invalid server version.");

            return remote > local
                ? UpdateDecision.Available(isRequired)
                : UpdateDecision.UpToDate();
        }
    }

    /// <summary>Checks manifest metadata after UpdatePolicy has found a newer version.</summary>
    public static class BackgroundUpdatePolicy
    {
        private const string ReleaseRoot = "https://github.com/muhammadbayoumi/mbiX-hub/releases/download/";

        public static bool ShouldStage(object isBackground, bool isRequired, string version, string url, string sha256)
        {
            // Only the literal JSON boolean true enables an unattended download.
            return isBackground is true && !isRequired && IsValidPackage(version, url, sha256);
        }

        // Manual, required and background updates all consume the same published package.
        public static bool IsValidPackage(string version, string url, string sha256)
        {
            // Round-trip to exclude abbreviated versions, signs, whitespace and zero padding.
            if (!Version.TryParse(version, out var parsed) || parsed.Revision < 0 ||
                !string.Equals(version, parsed.ToString(4), StringComparison.Ordinal))
                return false;

            var expectedUrl = $"{ReleaseRoot}v{version}/{version}.zip";
            if (!string.Equals(url, expectedUrl, StringComparison.Ordinal)) return false;

            return HashVerification.IsValid(sha256);
        }
    }

    // ══════════════════════════════════════════════════════════════════════════════════════════════
    // Available-update carrier (8A) — replaces a positional SetUpdateResult(...) argument list.
    // ══════════════════════════════════════════════════════════════════════════════════════════════

    /// <summary>Immutable description of an available update, handed to the state on a positive check.</summary>
    public sealed class UpdateAvailability
    {
        public string Version { get; }
        public string DownloadUrl { get; }
        public string Notes { get; }
        public string Sha256 { get; }
        public bool IsRequired { get; }

        // A decision about a verified package cannot be reused for a replacement ZIP.
        public bool SamePackage(UpdateAvailability other)
            => other != null && Version == other.Version && DownloadUrl == other.DownloadUrl
               && HashVerification.Matches(Sha256, other.Sha256);

        // A click on an advertised offer covers only that package and that policy.
        // A retry after an error is a check and carries no install approval.
        public bool MatchesInstallRequest(UpdateAvailability requested)
            => SamePackage(requested) && IsRequired == requested.IsRequired;

        public UpdateAvailability(string version, string downloadUrl, string notes, string sha256, bool isRequired)
        {
            Version = version;
            DownloadUrl = downloadUrl;
            Notes = notes;
            Sha256 = sha256;
            IsRequired = isRequired;
        }
    }

    // ══════════════════════════════════════════════════════════════════════════════════════════════
    // Package integrity guards (12A).
    // ══════════════════════════════════════════════════════════════════════════════════════════════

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
            // A ZIP made on Windows can contain either separator even on a Unix test host.
            if (Path.DirectorySeparatorChar == '/')
            {
                entryFullName = entryFullName.Replace('\\', '/');
                if (entryFullName.Length > 1 && entryFullName[1] == ':')
                {
                    resolvedFullPath = null;
                    return false;
                }
            }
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
        public static bool IsValid(string digest)
        {
            if (digest == null || digest.Length != 64) return false;
            foreach (char c in digest)
                if (!Uri.IsHexDigit(c)) return false;
            return true;
        }

        /// <summary>Case-insensitive, whitespace-trimmed comparison of the expected vs actual hex digest.</summary>
        public static bool Matches(string expected, string actual)
            => !string.IsNullOrWhiteSpace(expected)
               && !string.IsNullOrWhiteSpace(actual)
               && string.Equals(expected.Trim(), actual.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    // ══════════════════════════════════════════════════════════════════════════════════════════════
    // Legacy purge rules (U-1, #134). Kept for standalone maintenance. Normal updates
    // never walk, clear or remove registry entries (#3165).
    // ══════════════════════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Decides which registry entries the updater's purge deletes. Both rules match on the add-in's
    /// identity, so anything else whose names carry <see cref="Identity.StorageKey"/> or
    /// <see cref="Identity.Product"/> goes too: that is why a second product may use neither (design X10).
    /// </summary>
    public static class PurgeRules
    {
        /// <summary>The value under an Uninstall entry that holds the name Programs and Features lists.</summary>
        public const string DisplayNameValue = "DisplayName";

        /// <summary>The value under a VSTA solution entry that holds the address it was installed from.</summary>
        public const string UrlValue = "Url";

        /// <summary>
        /// True when an entry under an Uninstall key is this add-in's: its key name or its display name
        /// contains <see cref="Identity.StorageKey"/>, or its display name contains
        /// <see cref="Identity.Product"/>, ignoring case. A missing display name matches nothing.
        /// </summary>
        public static bool IsOwnUninstallEntry(string keyName, string displayName)
        {
            string name = keyName ?? "";
            string display = displayName ?? "";
            return name.IndexOf(Identity.StorageKey, StringComparison.OrdinalIgnoreCase) >= 0
                || display.IndexOf(Identity.StorageKey, StringComparison.OrdinalIgnoreCase) >= 0
                || display.IndexOf(Identity.Product, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// True when a VSTA solution entry is this add-in's: its URL contains <see cref="Identity.StorageKey"/>
        /// with case respected, an ordinal match, unlike the Uninstall rule. A missing URL matches nothing.
        /// </summary>
        public static bool IsOwnVstaSolution(string url)
            => url != null && url.IndexOf(Identity.StorageKey, StringComparison.Ordinal) >= 0;
    }
}
