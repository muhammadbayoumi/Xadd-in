/* ========================================================================================================
 * FILE: SecurityContext.cs (Core.Security)
 * --------------------------------------------------------------------------------------------------------
 * التعديلات:
 * 1. تم تحديث الـ Snapshot ليدعم فئة Enterprise الجديدة.
 * 2. الربط المباشر مع قيم LicenseTier الموحدة (0, 10, 20, 30, 100).
 * 3. تحسين منطق اتخاذ القرار ليكون المحرك الرئيسي خلف جداول الـ Navigation والـ Definitions.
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
        bool IsUserActive { get; }
        bool CanOpenTable(LicenseTier requiredTier, bool isTableActive);
        bool IsColumnAllowed(LicenseTier requiredTier, bool isVisible);
        bool CanSyncSource(LicenseTier requiredTier, string sourceRegion, bool isSourceActive);
    }

    public static class SecurityContext
    {
        private const string SourceName = "SecurityKernel";

        private sealed class ContextSnapshot
        {
            public readonly LicenseTier Tier;
            public readonly int Weight;
            public readonly string Region;
            public readonly bool IsActive;
            public readonly bool IsGlobal;
            public readonly bool IsEnterprise; // جديد
            public readonly bool IsAdmin;

            public ContextSnapshot(LicenseTier tier, string region, bool isActive)
            {
                Tier = tier;
                Weight = (int)tier;
                Region = string.IsNullOrWhiteSpace(region) ? "GLOBAL" : region.Trim().ToUpperInvariant();

                IsActive = isActive;
                IsGlobal = Region == "GLOBAL";
                IsEnterprise = tier >= LicenseTier.Enterprise; // تم التعديل ليشمل Enterprise وما فوق
                IsAdmin = tier >= LicenseTier.Admin;
            }
        }

        private static volatile ContextSnapshot _state = new ContextSnapshot(LicenseTier.Free, "GLOBAL", false);
        private static ILoggerService _logger;

        public static void Initialize(ILoggerService logger) => _logger = logger;
        public static bool IsUserActive => _state.IsActive;

        public static void SetUserContext(UserProfile profile)
        {
            if (profile == null || !profile.IsActiveNow)
            {
                _state = new ContextSnapshot(LicenseTier.Free, "GLOBAL", false);
                _logger?.LogWarning("Security context reset to SAFE DEFAULT.", SourceName);
                return;
            }

            _state = new ContextSnapshot(profile.Tier, profile.RegionCode, true);
            _logger?.LogInfo($"Security Kernel Synced: [{profile.Tier}] Region: [{profile.RegionCode}]", SourceName);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static LicenseTier GetCurrentTier() => _state.Tier;

        // يستخدم عند الضغط على أزرار SYS_UI_NAVIGATION أو فتح SYS_DEFINITIONS
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool CanOpenTable(LicenseTier requiredTier, bool isTableActive)
        {
            var current = _state;
            return current.IsActive && isTableActive && current.Weight >= (int)requiredTier;
        }

        // يستخدم لفلترة الأعمدة في SYS_SCHEMA_RULES
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsColumnAllowed(LicenseTier requiredTier, bool isVisible)
        {
            var current = _state;
            return current.IsActive && isVisible && current.Weight >= (int)requiredTier;
        }

        // يستخدم للتحقق من مصادر البيانات في SYS_DATA_SOURCES
        public static bool CanSyncSource(LicenseTier requiredTier, string sourceRegion, bool isSourceActive)
        {
            var current = _state;

            if (!current.IsActive || !isSourceActive) return false;
            if (current.Weight < (int)requiredTier) return false;

            return IsRegionMatchInternal(current, sourceRegion);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsRegionMatchInternal(ContextSnapshot state, string sourceRegion)
        {
            if (string.IsNullOrWhiteSpace(sourceRegion) || sourceRegion.ToUpperInvariant() == "GLOBAL")
                return true;

            // الآدمن والمستخدم العالمي يرى كل المناطق، بينما المستخدم الإقليمي يرى منطقته فقط
            if (state.IsAdmin || state.IsGlobal) return true;

            return string.Equals(state.Region, sourceRegion.Trim().ToUpperInvariant(), StringComparison.Ordinal);
        }
    }

    // الـ Service Wrapper يبقى كما هو مع تحديث التواقيع
    public sealed class SecurityContextService : ISecurityContext
    {
        public void Initialize(ILoggerService logger) => SecurityContext.Initialize(logger);
        public void SetUserContext(UserProfile profile) => SecurityContext.SetUserContext(profile);
        public LicenseTier GetCurrentTier() => SecurityContext.GetCurrentTier();
        public bool IsUserActive => SecurityContext.IsUserActive;

        public bool CanOpenTable(LicenseTier required, bool isTableActive)
            => SecurityContext.CanOpenTable(required, isTableActive);

        public bool IsColumnAllowed(LicenseTier required, bool isVisible)
            => SecurityContext.IsColumnAllowed(required, isVisible);

        public bool CanSyncSource(LicenseTier required, string region, bool isSourceActive)
            => SecurityContext.CanSyncSource(required, region, isSourceActive);
    }
}