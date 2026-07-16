/* ========================================================================================================
 * FILE: SecurityContext.cs (Core.Security)
 * --------------------------------------------------------------------------------------------------------
 * Updated design philosophy:
 * 1. Single Source of Truth: the core is the sole authority for the access decision (Access Decision).
 * 2. Status-Locked: no permission is granted even if the user is Admin when the license is Expired.
 * 3. High Performance: keep Inlining to guarantee a sub-millisecond response.
 * 4. Atomic Transitions: swapping states (Snapshots) guarantees no oscillating state occurs during the check.
 * --------------------------------------------------------------------------------------------------------
 * OWNERSHIP (A1): the authorization state now lives on the DI-registered SecurityContextService INSTANCE,
 * not a process-global static. The interface is therefore a real, substitutable, per-instance seam — the
 * trust boundary can be constructed with a known profile and asserted in isolation (no static leakage
 * across parallel tests). The logger is constructor-injected; the old Initialize(ILoggerService) hook was
 * never called from composition, so every security-transition log was silently dropped — that is fixed.
 * --------------------------------------------------------------------------------------------------------
 * FIX LOG:
 * [v1.1] Unified region casing — all comparisons use ToUpperInvariant() consistently.
 *        Root cause: Server sends "Global" (mixed) → UserProfile stores "GLOBAL" (upper) →
 *        ContextSnapshot compared to "Global" → IsGlobal = false → all region checks failed.
 *        Three fixes applied:
 *          1. ContextSnapshot default uses "GLOBAL" (was "Global")
 *          2. IsGlobal compares to "GLOBAL" (was "Global")
 *          3. IsRegionMatchInternal compares ToUpperInvariant() to "GLOBAL" (was "Global")
 * ======================================================================================================== */

using System;
using System.Runtime.CompilerServices;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Core.Logging;

namespace mbiXaddin.Core.Security
{
    /// <summary>
    /// How trustworthy the CURRENT tier is (Signed Entitlement Kernel):
    ///   Unverified  — nobody answered: tier is the Free safe-default (or a stale leftover).
    ///   CachedGrace — restored from the RSA-signed offline proof within the grace window.
    ///                 Trusted for READ access only; must NEVER satisfy the deletion gate.
    ///   Verified    — a signed live server response was applied THIS session (including a
    ///                 signed "expired/suspended" answer — a verified truth the user won't like).
    /// </summary>
    public enum TierVerification { Unverified = 0, CachedGrace = 1, Verified = 2 }

    public interface ISecurityContext
    {
        void SetUserContext(UserProfile profile);
        void SetOfflineContext(UserProfile cachedProfile);
        string GetCurrentRegion();

        LicenseTier GetCurrentTier();
        TierVerification Verification { get; }
        bool IsTierVerified { get; }
        bool IsUserActive { get; }

        bool CanOpenTable(LicenseTier requiredTier, bool isFeatureEnabled);
        bool IsColumnAllowed(LicenseTier requiredTier, bool isColumnVisible);
        bool CanSyncSource(LicenseTier requiredTier, string sourceRegion, bool isSourceActive);
        bool IsRegionMatch(string sourceRegion);
    }

    /// <summary>
    /// The single owner of the add-in's authorization decision (tier / region / active + verification
    /// trust). Registered as a DI singleton; the trust boundary is a real per-instance seam, not a
    /// process-global static, so it can be substituted and exercised in isolation. Transitions are
    /// atomic (immutable snapshots swapped under a write lock) and fail-closed (an inactive/expired or
    /// null profile resets to the Free safe-default).
    /// </summary>
    public sealed class SecurityContextService : ISecurityContext
    {
        private const string SourceName = "SecurityContext";

        // ── The single constant for the word Global — do not write it as free text anywhere else ──
        private const string GlobalRegion = "GLOBAL";   // ← FIX: was "Global" in 3 places

        private sealed class ContextSnapshot
        {
            public readonly LicenseTier Tier;
            public readonly int Weight;
            public readonly string Region;
            public readonly bool IsActive;
            public readonly bool IsGlobal;
            public readonly bool IsAdmin;
            // Named VerificationState (not Verification) so it does not mask the outer
            // SecurityContextService.Verification property (NDepend ND2022).
            public readonly TierVerification VerificationState;

            public ContextSnapshot(LicenseTier tier, string region, bool isActive,
                TierVerification verification = TierVerification.Unverified)
            {
                Tier = Enum.IsDefined(typeof(LicenseTier), tier) ? tier : LicenseTier.Free;
                Weight = (int)Tier;

                // ── FIX 1: Default and the IsGlobal value both use GlobalRegion (GLOBAL) ──
                Region = string.IsNullOrWhiteSpace(region)
                    ? GlobalRegion
                    : region.Trim().ToUpperInvariant();   // UserProfile sends GLOBAL → stays GLOBAL

                IsActive = isActive;
                IsGlobal = Region == GlobalRegion;        // ← FIX 2: was == "Global"
                IsAdmin = Tier == LicenseTier.Admin;
                VerificationState = verification;
            }
        }

        private volatile ContextSnapshot _state =
            new ContextSnapshot(LicenseTier.Free, GlobalRegion, false);
        private readonly object _writeLock = new object();
        private readonly ILoggerService _logger;

        // The logger is optional so a test can construct the trust boundary without a logging stack; in
        // production the DI container injects the registered ILoggerService singleton.
        public SecurityContextService(ILoggerService logger = null)
        {
            _logger = logger;
        }

        public bool IsUserActive => _state.IsActive;

        public TierVerification Verification => _state.VerificationState;

        /// <summary>
        /// True ONLY when a signed live server response was applied this session. This is the sole
        /// signal ReconciliationGate may consume: CachedGrace/Unverified can never enable a purge.
        /// </summary>
        public bool IsTierVerified => _state.VerificationState == TierVerification.Verified;

        public void SetUserContext(UserProfile profile)
        {
            lock (_writeLock)
            {
                // BOTH branches stamp Verified: this method's only caller is the signed-response
                // path, and a signed "expired/suspended" answer is verified truth (D5) — it must
                // keep enforcement (purge/watermark) working, and must never be revived by a
                // stale offline proof.
                if (profile == null || !profile.IsActiveNow)
                {
                    _state = new ContextSnapshot(LicenseTier.Free, GlobalRegion, false,
                        TierVerification.Verified);
                    _logger?.LogWarning("Security context reset to SAFE DEFAULT (Unauthorized).", SourceName);
                    return;
                }

                _state = new ContextSnapshot(profile.Tier, profile.RegionCode, true,
                    TierVerification.Verified);
                _logger?.LogInfo(
                    string.Format("Security Kernel Synchronized: [{0}] Region: [{1}]",
                        profile.Tier, profile.RegionCode),
                    SourceName);
            }
        }

        /// <summary>
        /// Seeds the kernel from the RSA-verified OFFLINE proof (grace window). Grants READ access
        /// only: IsActive=true so GATE1/GATE2/column-masking honour the cached tier, but the state
        /// is CachedGrace — never Verified — so no destructive path can act on it.
        /// Never overwrites a Verified snapshot (a live signed answer always outranks the cache);
        /// the lock makes that invariant atomic against a concurrent SetUserContext.
        /// </summary>
        public void SetOfflineContext(UserProfile cachedProfile)
        {
            if (cachedProfile == null) return;

            lock (_writeLock)
            {
                if (_state.VerificationState == TierVerification.Verified)
                {
                    _logger?.LogDebug(
                        "Offline entitlement ignored: a live verified context is already in effect.",
                        SourceName);
                    return;
                }

                _state = new ContextSnapshot(cachedProfile.Tier, cachedProfile.RegionCode, true,
                    TierVerification.CachedGrace);
                _logger?.LogInfo(
                    string.Format("Security Kernel seeded from signed offline proof: [{0}] Region: [{1}] (grace).",
                        cachedProfile.Tier, cachedProfile.RegionCode),
                    SourceName);
            }
        }

        // ── Decision-making engine (Decision Engine) ──

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public LicenseTier GetCurrentTier() => _state.Tier;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool CanOpenTable(LicenseTier requiredTier, bool isFeatureEnabled)
        {
            var c = _state;
            return c.IsActive && isFeatureEnabled && c.Weight >= (int)requiredTier;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsColumnAllowed(LicenseTier requiredTier, bool isColumnVisible)
        {
            var c = _state;
            return c.IsActive && isColumnVisible && c.Weight >= (int)requiredTier;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public string GetCurrentRegion() => _state.Region;

        public bool CanSyncSource(LicenseTier requiredTier, string sourceRegion, bool isSourceActive)
        {
            var c = _state;
            if (!c.IsActive || !isSourceActive) return false;
            if (c.Weight < (int)requiredTier) return false;
            return IsRegionMatchInternal(c, sourceRegion);
        }

        /// <summary>
        /// Region-only check — does not require an active license.
        /// Used in DataIngestionService for the free sources (Free tier).
        /// When the license expires → state.Region = "GLOBAL" → always true.
        /// </summary>
        public bool IsRegionMatch(string sourceRegion)
            => IsRegionMatchInternal(_state, sourceRegion);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsRegionMatchInternal(ContextSnapshot state, string sourceRegion)
        {
            // A source with no geographic restriction → available to everyone
            if (string.IsNullOrWhiteSpace(sourceRegion)) return true;

            // ── FIX 3: compare against GLOBAL, not "Global" ──
            string srcUpper = sourceRegion.Trim().ToUpperInvariant();
            if (srcUpper == GlobalRegion) return true;              // SOURCE_REGION="GLOBAL" → available to everyone

            if (state.IsAdmin || state.IsGlobal) return true;      // Global/Admin user → reaches everything

            return string.Equals(state.Region, srcUpper, StringComparison.Ordinal);
        }
    }
}

/*
 * ============================================================
 * USER GUIDE
 * ============================================================
 * The golden rule — do not write "Global" or "global" as free text:
 *   ✅ Use the constant: GlobalRegion  (inside this file)
 *   ✅ Or compare after ToUpperInvariant() == "GLOBAL"
 *
 * The correct data source:
 *   Server  → sends  "Global"  (mixed)
 *   UserProfile setter → stores "GLOBAL" (ToUpperInvariant)
 *   ContextSnapshot    → compares against "GLOBAL" ← this file
 *
 * IsRegionMatch decision table:
 *   SOURCE_REGION=""       → true  (no restriction)
 *   SOURCE_REGION="GLOBAL" → true  (available to everyone)
 *   user.IsGlobal=true     → true  (global user)
 *   user.IsAdmin=true      → true  (admin)
 *   user.Region="EG", src="EG" → true
 *   user.Region="SA", src="EG" → false
 * ============================================================
 */
