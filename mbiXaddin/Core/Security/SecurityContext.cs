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
    public interface ISecurityContext
    {
        void Initialize(ILoggerService logger);
        void SetUserContext(UserProfile profile);
        string GetCurrentRegion();

        LicenseTier GetCurrentTier();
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
        public LicenseTier GetCurrentTier() => SecurityContext.GetCurrentTier();
        public string GetCurrentRegion() => SecurityContext.GetCurrentRegion();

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

            public ContextSnapshot(LicenseTier tier, string region, bool isActive)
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
            }
        }

        private static volatile ContextSnapshot _state =
            new ContextSnapshot(LicenseTier.Free, GlobalRegion, false);
        private static ILoggerService _logger;

        public static void Initialize(ILoggerService logger) => _logger = logger;

        public static bool IsUserActive => _state.IsActive;

        public static void SetUserContext(UserProfile profile)
        {
            if (profile == null || !profile.IsActiveNow)
            {
                _state = new ContextSnapshot(LicenseTier.Free, GlobalRegion, false);
                _logger?.LogWarning("Security context reset to SAFE DEFAULT (Unauthorized).", SourceName);
                return;
            }

            _state = new ContextSnapshot(profile.Tier, profile.RegionCode, true);
            _logger?.LogInfo(
                string.Format("Security Kernel Synchronized: [{0}] Region: [{1}]",
                    profile.Tier, profile.RegionCode),
                SourceName);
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