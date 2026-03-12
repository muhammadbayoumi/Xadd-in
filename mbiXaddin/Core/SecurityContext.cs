/* ========================================================================================================
 * FILE: SecurityContext.cs (Core.Security)
 * --------------------------------------------------------------------------------------------------------
 * الفلسفة التصميمية المحدثة:
 * 1. Single Source of Truth: النواة هي المسؤولة الوحيدة عن قرار الوصول (Access Decision).
 * 2. Status-Locked: لا يتم منح أي صلاحية حتى لو كان المستخدم Admin إذا كانت الرخصة Expired.
 * 3. High Performance: الحفاظ على Inlining لضمان استجابة في أجزاء من الملي ثانية.
 * 4. Atomic Transitions: تبديل الحالات (Snapshots) يضمن عدم حدوث حالة متذبذبة أثناء الفحص.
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

        LicenseTier GetCurrentTier();
        bool IsUserActive { get; } // جديد: للتأكد من حالة المستخدم بسرعة

        bool CanOpenTable(LicenseTier requiredTier, bool isFeatureEnabled);
        bool IsColumnAllowed(LicenseTier requiredTier, bool isColumnVisible);
        bool CanSyncSource(LicenseTier requiredTier, string sourceRegion, bool isSourceActive);
    }

    public sealed class SecurityContextService : ISecurityContext
    {
        public void Initialize(ILoggerService logger) => SecurityContext.Initialize(logger);
        public void SetUserContext(UserProfile profile) => SecurityContext.SetUserContext(profile);
        public LicenseTier GetCurrentTier() => SecurityContext.GetCurrentTier();
        public bool IsUserActive => SecurityContext.IsUserActive;

        public bool CanOpenTable(LicenseTier required, bool isFeatureEnabled)
            => SecurityContext.CanOpenTable(required, isFeatureEnabled);

        public bool IsColumnAllowed(LicenseTier required, bool isColumnVisible)
            => SecurityContext.IsColumnAllowed(required, isColumnVisible);

        public bool CanSyncSource(LicenseTier required, string region, bool isSourceActive)
            => SecurityContext.CanSyncSource(required, region, isSourceActive);
    }

    public static class SecurityContext
    {
        private const string SourceName = "SecurityContext";

        private sealed class ContextSnapshot
        {
            public readonly LicenseTier Tier;
            public readonly int Weight;
            public readonly string Region;
            public readonly bool IsActive; // القفل الأمني الأساسي
            public readonly bool IsGlobal;
            public readonly bool IsAdmin;

            public ContextSnapshot(LicenseTier tier, string region, bool isActive)
            {
                Tier = Enum.IsDefined(typeof(LicenseTier), tier) ? tier : LicenseTier.Free;
                Weight = (int)Tier;
                Region = string.IsNullOrWhiteSpace(region) ? "Global" : region.Trim().ToUpperInvariant();

                IsActive = isActive;
                IsGlobal = Region == "Global";
                IsAdmin = Tier == LicenseTier.Admin;
            }
        }

        private static volatile ContextSnapshot _state = new ContextSnapshot(LicenseTier.Free, "Global", false);
        private static ILoggerService _logger;

        public static void Initialize(ILoggerService logger) => _logger = logger;

        public static bool IsUserActive => _state.IsActive;

        public static void SetUserContext(UserProfile profile)
        {
            if (profile == null || !profile.IsActiveNow)
            {
                _state = new ContextSnapshot(LicenseTier.Free, "Global", false);
                _logger?.LogWarning("Security context reset to SAFE DEFAULT (Unauthorized).", SourceName);
                return;
            }

            _state = new ContextSnapshot(profile.Tier, profile.RegionCode, true);
            _logger?.LogInfo($"Security Kernel Synchronized: [{profile.Tier}] Region: [{profile.RegionCode}]", SourceName);
        }

        // --- محرك اتخاذ القرار (Decision Engine) ---

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static LicenseTier GetCurrentTier() => _state.Tier;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool CanOpenTable(LicenseTier requiredTier, bool isFeatureEnabled)
        {
            var current = _state;
            // الشرط: الرخصة مفعلة + الميزة مفعلة برمجياً + الوزن كافٍ
            return current.IsActive && isFeatureEnabled && current.Weight >= (int)requiredTier;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsColumnAllowed(LicenseTier requiredTier, bool isColumnVisible)
        {
            var current = _state;
            return current.IsActive && isColumnVisible && current.Weight >= (int)requiredTier;
        }

        public static bool CanSyncSource(LicenseTier requiredTier, string sourceRegion, bool isSourceActive)
        {
            var current = _state;

            if (!current.IsActive || !isSourceActive) return false;
            if (current.Weight < (int)requiredTier) return false;

            return IsRegionMatchInternal(current, sourceRegion);
        }

        /// <summary>
        /// Region-only check — does NOT require an active license.
        /// Used by DataIngestionService for Free-tier sources.
        /// Expired license → state.Region = "Global" → always returns true.
        /// </summary>
        public static bool IsRegionMatch(string sourceRegion)
            => IsRegionMatchInternal(_state, sourceRegion);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsRegionMatchInternal(ContextSnapshot state, string sourceRegion)
        {
            if (string.IsNullOrWhiteSpace(sourceRegion) || sourceRegion.ToUpperInvariant() == "Global")
                return true;

            if (state.IsAdmin || state.IsGlobal) return true;

            return string.Equals(state.Region, sourceRegion.Trim().ToUpperInvariant(), StringComparison.Ordinal);
        }
    }
}