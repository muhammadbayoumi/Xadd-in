/* ========================================================================================================
 * FILE: SecurityContext.cs (Core.Security)
 * --------------------------------------------------------------------------------------------------------
 * الفلسفة التصميمية:
 * 1. Security Kernel: المحرك المركزي لاتخاذ قرارات الوصول (Access Control).
 * 2. High Performance: استخدام الـ Inlining لضمان سرعة الفحص داخل الحلقات التكرارية الضخمة.
 * 3. Atomic Snapshots: حماية ضد الـ Thread-Racing عبر تبادل الحالات بشكل ذري.
 * 4. Region-Aware: فصل الصلاحيات بناءً على المستوى (Tier) والمنطقة الجغرافية (Region).
 * ======================================================================================================== */

using System;
using System.Runtime.CompilerServices;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Infrastructure.Logging;

namespace mbiXaddin.Core.Security
{
    // ==============================================================================
    // SECTION 1: INTERFACE
    // ==============================================================================
    public interface ISecurityContext
    {
        void Initialize(ILoggerService logger);
        void SetUserContext(UserProfile profile);

        LicenseTier GetCurrentTier();
        bool IsAdmin();

        bool CanOpenTable(LicenseTier requiredTier, bool isActive);
        bool IsColumnAllowed(LicenseTier requiredTier, bool isVisible);
        bool CanSyncSource(LicenseTier requiredTier, string sourceRegion, bool isActive);
    }

    // ==============================================================================
    // SECTION 2: ADAPTER FOR DI
    // ==============================================================================
    public sealed class SecurityContextService : ISecurityContext
    {
        public void Initialize(ILoggerService logger) => SecurityContext.Initialize(logger);
        public void SetUserContext(UserProfile profile) => SecurityContext.SetUserContext(profile);
        public LicenseTier GetCurrentTier() => SecurityContext.GetCurrentTier();
        public bool IsAdmin() => SecurityContext.IsAdmin();
        public bool CanOpenTable(LicenseTier required, bool active) => SecurityContext.CanOpenTable(required, active);
        public bool IsColumnAllowed(LicenseTier required, bool visible) => SecurityContext.IsColumnAllowed(required, visible);
        public bool CanSyncSource(LicenseTier required, string region, bool active) => SecurityContext.CanSyncSource(required, region, active);
    }

    // ==============================================================================
    // SECTION 3: STATIC KERNEL (The Engine)
    // ==============================================================================
    public static class SecurityContext
    {
        private const string SourceName = "SecurityKernel";

        // اللقطة الداخلية للحالة (غير قابلة للتعديل)
        private sealed class ContextSnapshot
        {
            public readonly LicenseTier Tier;
            public readonly int Weight;
            public readonly string Region;
            public readonly bool IsGlobal;
            public readonly bool IsAdmin;

            public ContextSnapshot(LicenseTier tier, string region)
            {
                // التأكد من أن المستوى معرف برمجياً، وإلا العودة للمجاني
                Tier = Enum.IsDefined(typeof(LicenseTier), tier) ? tier : LicenseTier.Free;
                Weight = (int)Tier;

                // تنظيف وتوحيد كود المنطقة
                Region = string.IsNullOrWhiteSpace(region) ? "GLOBAL" : region.Trim().ToUpperInvariant();
                IsGlobal = Region == "GLOBAL";
                IsAdmin = Tier == LicenseTier.Admin;
            }
        }

        // Volatile لضمان الرؤية اللحظية عبر جميع خيوط المعالجة
        private static volatile ContextSnapshot _state = new ContextSnapshot(LicenseTier.Free, "GLOBAL");
        private static ILoggerService _logger;

        public static void Initialize(ILoggerService logger) => _logger = logger;

        /// <summary>
        /// تحديث نواة الحماية بناءً على ملف المستخدم الجديد.
        /// في حال كان الملف غير نشط، تعود النواة للوضع المجاني فوراً.
        /// </summary>
        public static void SetUserContext(UserProfile profile)
        {
            if (profile == null || !profile.IsActiveAt(DateTime.UtcNow))
            {
                _state = new ContextSnapshot(LicenseTier.Free, "GLOBAL");
                _logger?.LogWarning("Security context reset to SAFE DEFAULT (Inactive/Null profile).", SourceName);
                return;
            }

            _state = new ContextSnapshot(profile.Tier, profile.RegionCode);
            _logger?.LogInfo($"Security Kernel Updated: {profile.Tier} | Region: {profile.RegionCode}", SourceName);
        }

        // --- وظائف فحص الوصول (Access Control) ---

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static LicenseTier GetCurrentTier() => _state.Tier;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsAdmin() => _state.IsAdmin;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool CanOpenTable(LicenseTier requiredTier, bool isActive)
        {
            if (!isActive) return false;
            var current = _state; // أخذ مرجع محلي للـ Snapshot
            return current.Weight >= (int)requiredTier;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsColumnAllowed(LicenseTier requiredTier, bool isVisible)
        {
            if (!isVisible) return false;
            return _state.Weight >= (int)requiredTier;
        }

        /// <summary>
        /// يتحقق مما إذا كان مصدر البيانات متوافقاً مع مستوى رخصة المستخدم ومنطقته الجغرافية.
        /// </summary>
        public static bool CanSyncSource(LicenseTier requiredTier, string sourceRegion, bool isActive)
        {
            if (!isActive) return false;

            var current = _state;

            // 1. فحص المستوى (Tier Weight)
            if (current.Weight < (int)requiredTier) return false;

            // 2. فحص المنطقة (Region Matching)
            return IsRegionMatchInternal(current, sourceRegion);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsRegionMatchInternal(ContextSnapshot state, string sourceRegion)
        {
            // إذا كان المصدر عالمياً، فهو متاح للجميع
            if (string.IsNullOrWhiteSpace(sourceRegion)) return true;

            string target = sourceRegion.Trim().ToUpperInvariant();
            if (target == "GLOBAL") return true;

            // الأدمن والمستخدمين العالميين يملكون صلاحية الوصول لكل المناطق
            if (state.IsAdmin || state.IsGlobal) return true;

            // مقارنة سريعة بين منطقة المستخدم ومنطقة المصدر
            return string.Equals(state.Region, target, StringComparison.Ordinal);
        }
    }
}