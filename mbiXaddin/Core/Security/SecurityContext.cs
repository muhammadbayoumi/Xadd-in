/* ========================================================================================================
 * FILE: SecurityContext.cs (Core.Security)
 * --------------------------------------------------------------------------------------------------------
 * الفلسفة التصميمية المحدثة:
 * 1. Single Source of Truth: النواة هي المسؤولة الوحيدة عن قرار الوصول (Access Decision).
 * 2. Status-Locked: لا يتم منح أي صلاحية حتى لو كان المستخدم Admin إذا كانت الرخصة Expired.
 * 3. High Performance: الحفاظ على Inlining لضمان استجابة في أجزاء من الملي ثانية.
 * 4. Atomic Transitions: تبديل الحالات (Snapshots) يضمن عدم حدوث حالة متذبذبة أثناء الفحص.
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
using mbiXaddin.Infrastructure.Logging;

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
        void Initialize(ILoggerService logger);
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

    public sealed class SecurityContextService : ISecurityContext
    {
        public void Initialize(ILoggerService logger) => SecurityContext.Initialize(logger);
        public void SetUserContext(UserProfile profile) => SecurityContext.SetUserContext(profile);
        public void SetOfflineContext(UserProfile cachedProfile) => SecurityContext.SetOfflineContext(cachedProfile);
        public LicenseTier GetCurrentTier() => SecurityContext.GetCurrentTier();
        public string GetCurrentRegion() => SecurityContext.GetCurrentRegion();

        public TierVerification Verification => SecurityContext.Verification;
        public bool IsTierVerified => SecurityContext.IsTierVerified;
        public bool IsUserActive => SecurityContext.IsUserActive;

        public bool CanOpenTable(LicenseTier required, bool isFeatureEnabled)
            => SecurityContext.CanOpenTable(required, isFeatureEnabled);

        public bool IsColumnAllowed(LicenseTier required, bool isColumnVisible)
            => SecurityContext.IsColumnAllowed(required, isColumnVisible);

        public bool CanSyncSource(LicenseTier required, string region, bool isSourceActive)
            => SecurityContext.CanSyncSource(required, region, isSourceActive);

        public bool IsRegionMatch(string sourceRegion)
            => SecurityContext.IsRegionMatch(sourceRegion);
    }

    public static class SecurityContext
    {
        private const string SourceName = "SecurityContext";

        // ── الثابت الوحيد لكلمة Global — لا تكتبها كنص حر في أي مكان آخر ──
        private const string GlobalRegion = "GLOBAL";   // ← FIX: كانت "Global" في 3 أماكن

        private sealed class ContextSnapshot
        {
            public readonly LicenseTier Tier;
            public readonly int Weight;
            public readonly string Region;
            public readonly bool IsActive;
            public readonly bool IsGlobal;
            public readonly bool IsAdmin;
            // Named VerificationState (not Verification) so it does not mask the outer
            // SecurityContext.Verification static property (NDepend ND2022).
            public readonly TierVerification VerificationState;

            public ContextSnapshot(LicenseTier tier, string region, bool isActive,
                TierVerification verification = TierVerification.Unverified)
            {
                Tier = Enum.IsDefined(typeof(LicenseTier), tier) ? tier : LicenseTier.Free;
                Weight = (int)Tier;

                // ── FIX 1: Default وقيمة IsGlobal كلاهما يستخدمان GlobalRegion (GLOBAL) ──
                Region = string.IsNullOrWhiteSpace(region)
                    ? GlobalRegion
                    : region.Trim().ToUpperInvariant();   // UserProfile يُرسل GLOBAL → يبقى GLOBAL

                IsActive = isActive;
                IsGlobal = Region == GlobalRegion;        // ← FIX 2: كانت == "Global"
                IsAdmin = Tier == LicenseTier.Admin;
                VerificationState = verification;
            }
        }

        private static volatile ContextSnapshot _state =
            new ContextSnapshot(LicenseTier.Free, GlobalRegion, false);
        private static readonly object _writeLock = new object();
        private static ILoggerService _logger;

        public static void Initialize(ILoggerService logger) => _logger = logger;

        public static bool IsUserActive => _state.IsActive;

        public static TierVerification Verification => _state.VerificationState;

        /// <summary>
        /// True ONLY when a signed live server response was applied this session. This is the sole
        /// signal ReconciliationGate may consume: CachedGrace/Unverified can never enable a purge.
        /// </summary>
        public static bool IsTierVerified => _state.VerificationState == TierVerification.Verified;

        public static void SetUserContext(UserProfile profile)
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
        public static void SetOfflineContext(UserProfile cachedProfile)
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

        // ── محرك اتخاذ القرار (Decision Engine) ──

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static LicenseTier GetCurrentTier() => _state.Tier;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool CanOpenTable(LicenseTier requiredTier, bool isFeatureEnabled)
        {
            var c = _state;
            return c.IsActive && isFeatureEnabled && c.Weight >= (int)requiredTier;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsColumnAllowed(LicenseTier requiredTier, bool isColumnVisible)
        {
            var c = _state;
            return c.IsActive && isColumnVisible && c.Weight >= (int)requiredTier;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static string GetCurrentRegion() => _state.Region;

        public static bool CanSyncSource(LicenseTier requiredTier, string sourceRegion, bool isSourceActive)
        {
            var c = _state;
            if (!c.IsActive || !isSourceActive) return false;
            if (c.Weight < (int)requiredTier) return false;
            return IsRegionMatchInternal(c, sourceRegion);
        }

        /// <summary>
        /// Region-only check — لا تشترط رخصة فعالة.
        /// مستخدمة في DataIngestionService للمصادر المجانية (Free tier).
        /// عند انتهاء الرخصة → state.Region = "GLOBAL" → دائماً true.
        /// </summary>
        public static bool IsRegionMatch(string sourceRegion)
            => IsRegionMatchInternal(_state, sourceRegion);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsRegionMatchInternal(ContextSnapshot state, string sourceRegion)
        {
            // مصدر بلا قيد جغرافي → متاح للجميع
            if (string.IsNullOrWhiteSpace(sourceRegion)) return true;

            // ── FIX 3: المقارنة بـ GLOBAL وليس "Global" ──
            string srcUpper = sourceRegion.Trim().ToUpperInvariant();
            if (srcUpper == GlobalRegion) return true;              // SOURCE_REGION="GLOBAL" → متاح للجميع

            if (state.IsAdmin || state.IsGlobal) return true;      // مستخدم Global/Admin → يصل لكل شيء

            return string.Equals(state.Region, srcUpper, StringComparison.Ordinal);
        }
    }
}

/*
 * ============================================================
 * USER GUIDE
 * ============================================================
 * القاعدة الذهبية — لا تكتب "Global" أو "global" كنص حر:
 *   ✅ استخدم الثابت: GlobalRegion  (داخل هذا الملف)
 *   ✅ أو قارن بعد ToUpperInvariant() == "GLOBAL"
 *
 * مصدر البيانات الصحيح:
 *   Server  → يُرسل  "Global"  (mixed)
 *   UserProfile setter → يخزن "GLOBAL" (ToUpperInvariant)
 *   ContextSnapshot    → يُقارن بـ "GLOBAL" ← هذا الملف
 *
 * جدول قرار IsRegionMatch:
 *   SOURCE_REGION=""       → true  (بلا قيد)
 *   SOURCE_REGION="GLOBAL" → true  (متاح للجميع)
 *   user.IsGlobal=true     → true  (مستخدم عالمي)
 *   user.IsAdmin=true      → true  (مدير)
 *   user.Region="EG", src="EG" → true
 *   user.Region="SA", src="EG" → false
 * ============================================================
 */