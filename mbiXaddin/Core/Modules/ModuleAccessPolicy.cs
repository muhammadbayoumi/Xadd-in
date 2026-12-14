// ModuleAccessPolicy.cs: who may press a module's button (design 2.7). PURE, so it is file-linked into Core.Tests and
// UI.Tests. One function decides, called for the ribbon's state and again at the press, because a press can race a plan
// change. The module itself never reads a tier, a licence status or a switch.

using System;
using mbiXaddin.Core.Licensing;   // LicenseTier, the host's own enum

namespace mbiXaddin.Core.Modules
{
    /// <summary>The policy's answer. Pending is first, so a decision no one made waits rather than grants.</summary>
    public enum ModuleAccess { Pending, Enabled, Locked, Off }

    /// <summary>
    /// Whether a tier meets a required one. It mirrors the pinned entitlement's <c>Allows</c>
    /// (<c>IngestionResult.cs</c>) without its <c>IsActive</c> half, which the policy checks itself (design 2.7).
    /// </summary>
    public static class TierRule
    {
        public static bool Meets(LicenseTier tier, LicenseTier required) => (int)tier >= (int)required;
    }

    /// <summary>What the policy reads: the module's switch, and the licence facts from the security kernel.</summary>
    public readonly struct AccessFacts
    {
        public AccessFacts(ModuleSwitchState switchState, bool licenseLaneReady, bool isActive, LicenseTier tier)
        {
            Switch = switchState;
            LicenseLaneReady = licenseLaneReady;
            IsActive = isActive;
            Tier = tier;
        }

        /// <summary>What the module's switch row says.</summary>
        public ModuleSwitchState Switch { get; }

        /// <summary>The licence lane finished its first pass; it is marked ready on every path, so Pending always ends.</summary>
        public bool LicenseLaneReady { get; }

        /// <summary>The licence is active now.</summary>
        public bool IsActive { get; }

        /// <summary>The licence's tier.</summary>
        public LicenseTier Tier { get; }
    }

    /// <summary>The policy's answer and its reason code: "switched-off", "checking-plan", "plan", or null when enabled.</summary>
    public readonly struct ModuleAccessDecision : IEquatable<ModuleAccessDecision>
    {
        public ModuleAccessDecision(ModuleAccess access, string reason)
        {
            Access = access;
            Reason = reason;
        }

        public ModuleAccess Access { get; }

        public string Reason { get; }

        public bool Equals(ModuleAccessDecision other)
            => Access == other.Access && string.Equals(Reason, other.Reason, StringComparison.Ordinal);

        public override bool Equals(object obj) => obj is ModuleAccessDecision other && Equals(other);

        public override int GetHashCode() => ((int)Access * 397) ^ (Reason?.GetHashCode() ?? 0);

        /// <summary>The answer and its reason, such as "Locked (plan)", so a failed comparison says what differed.</summary>
        public override string ToString() => Reason == null ? Access.ToString() : Access + " (" + Reason + ")";
    }

    /// <summary>Decides access for one capability (design 2.7; guards G2 and G3).</summary>
    public static class ModuleAccessPolicy
    {
        /// <summary>
        /// Off when the switch is off; then Enabled for a Free capability in any licence state; then Pending until the
        /// licence lane is ready; then Enabled only for an active licence whose tier meets the capability's. The switch
        /// only ever takes away: On and Unknown decide as no row does.
        /// </summary>
        public static ModuleAccessDecision Decide(LicenseTier minTier, AccessFacts facts)
        {
            if (facts.Switch == ModuleSwitchState.Off) return new ModuleAccessDecision(ModuleAccess.Off, "switched-off");
            if (minTier == LicenseTier.Free) return new ModuleAccessDecision(ModuleAccess.Enabled, null);
            if (!facts.LicenseLaneReady) return new ModuleAccessDecision(ModuleAccess.Pending, "checking-plan");
            return facts.IsActive && TierRule.Meets(facts.Tier, minTier)
                ? new ModuleAccessDecision(ModuleAccess.Enabled, null)
                : new ModuleAccessDecision(ModuleAccess.Locked, "plan");
        }
    }
}
