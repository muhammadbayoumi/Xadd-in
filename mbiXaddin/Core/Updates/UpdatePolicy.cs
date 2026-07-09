// UpdatePolicy.cs — pure update-decision core extracted from UpdateService.CheckForUpdatesAsync
// (review decisions 2A + 6A). Given the local + remote versions and the server's "required" flag,
// it decides whether an update is available, the client is up to date, or the inputs are invalid —
// with NO I/O, network, or state dependencies, so it is unit-testable in the net8 test projects via
// source-linking (same pattern as UpdateButtonView / IconButtonPolicy).
//
// NOTE: the "silent patch" update type was removed from the system — updates are now either
// Normal (ribbon button only) or Required (locks the UI). Any isSilentPatch flag the server may
// still send is ignored by the caller and never reaches this policy.

using System;

namespace mbiXaddin.Core.Updates
{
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
    /// fetch, logging, and state mutation; this type only answers "given these versions and the
    /// required flag, what should happen?".
    /// </summary>
    public static class UpdatePolicy
    {
        /// <summary>Sentinel meaning the local version could not be resolved (mirrors Identity.UnknownVersion).</summary>
        private static readonly Version Unresolved = new Version(0, 0, 0, 0);

        /// <summary>Decides the update outcome from the local/remote versions and the required flag.</summary>
        /// <param name="localVersion">The running assembly version (e.g. Identity.Version).</param>
        /// <param name="remoteVersion">The version reported by the server manifest.</param>
        /// <param name="isRequired">Server flag: the update is mandatory.</param>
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
}
