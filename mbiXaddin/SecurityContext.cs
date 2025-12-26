/* ========================================================================================================
 * FILE: SecurityContext.cs (Core.Security)
 * --------------------------------------------------------------------------------------------------------
 * RESPONSIBILITY:
 *   - Central security kernel for permissions and access control.
 *   - Snapshot pattern for thread-safety and lock-free reads.
 *   - Bulletproof defaults on invalid / inactive profiles.
 *
 * NOTES:
 *   - No Marketing Telemetry.
 *   - Logging is optional (Initialize(logger)).
 *   - Uses LogDebug instead of LogTrace (to match your ILoggerService contract).
 *   - Interface is included at top of file (per your rule) via a facade adapter.
 * ======================================================================================================== */

using mbiXaddin.Core.Licensing;
using mbiXaddin.Infrastructure.Logging;
using System;
using System.Runtime.CompilerServices;

namespace mbiXaddin.Core.Security
{
    // ==============================================================================
    // SECTION 1: INTERFACE (per your rule)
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

    /// <summary>
    /// Adapter to allow DI/testing without breaking existing static calls.
    /// </summary>
    public sealed class SecurityContextService : ISecurityContext
    {
        public void Initialize(ILoggerService logger) => SecurityContext.Initialize(logger);
        public void SetUserContext(UserProfile profile) => SecurityContext.SetUserContext(profile);

        public LicenseTier GetCurrentTier() => SecurityContext.GetCurrentTier();
        public bool IsAdmin() => SecurityContext.IsAdmin();

        public bool CanOpenTable(LicenseTier requiredTier, bool isActive) => SecurityContext.CanOpenTable(requiredTier, isActive);
        public bool IsColumnAllowed(LicenseTier requiredTier, bool isVisible) => SecurityContext.IsColumnAllowed(requiredTier, isVisible);
        public bool CanSyncSource(LicenseTier requiredTier, string sourceRegion, bool isActive) => SecurityContext.CanSyncSource(requiredTier, sourceRegion, isActive);
    }

    // ==============================================================================
    // SECTION 2: STATIC KERNEL
    // ==============================================================================

    /// <summary>
    /// [SECURITY KERNEL]: Central engine for permissions and access control.
    /// Uses Snapshot pattern for thread-safety and high-performance lock-free access.
    /// Designed to be "Bulletproof" against malformed server data.
    /// </summary>
    public static class SecurityContext
    {
        private const string SourceName = "Security";

        // Internal Immutable Snapshot for consistent thread-safe state
        private sealed class ContextSnapshot
        {
            public readonly LicenseTier Tier;
            public readonly int Weight;
            public readonly string Region;
            public readonly bool IsUserGlobal;
            public readonly bool IsAdmin;

            public ContextSnapshot(LicenseTier tier, string region)
            {
                // Bulletproof tier: if enum numeric is invalid, force Free
                if (!Enum.IsDefined(typeof(LicenseTier), tier))
                    tier = LicenseTier.Free;

                Tier = tier;
                Weight = Math.Max(0, (int)tier);

                // Sanitize once for fast comparisons
                Region = (region ?? "GLOBAL").Trim().ToUpperInvariant();
                if (Region.Length == 0) Region = "GLOBAL";

                IsUserGlobal = string.Equals(Region, "GLOBAL", StringComparison.Ordinal);
                IsAdmin = (tier == LicenseTier.Admin);
            }
        }

        // Volatile ensures immediate visibility across CPU cores (reference swap is atomic)
        private static volatile ContextSnapshot _state = new ContextSnapshot(LicenseTier.Free, "GLOBAL");

        // Optional logger (injected during startup)
        private static ILoggerService _logger;

        public static void Initialize(ILoggerService logger)
        {
            _logger = logger; // may be null
        }

        // ==============================================================================
        // SECTION 1: STATE MANAGEMENT
        // ==============================================================================

        /// <summary>
        /// Updates the security context from a UserProfile.
        /// Falls back to safe defaults if profile is null or inactive.
        /// </summary>
        public static void SetUserContext(UserProfile profile)
        {
            if (profile == null || !profile.IsActiveAt(DateTime.UtcNow))
            {
                _state = new ContextSnapshot(LicenseTier.Free, "GLOBAL");
                _logger?.LogWarning("Security context reset to default (Profile null or inactive).", SourceName);
                return;
            }

            _state = new ContextSnapshot(profile.Tier, profile.RegionCode);
            _logger?.LogInfo($"Security context updated: Tier={_state.Tier}, Region={_state.Region}", SourceName);
        }

        // ==============================================================================
        // SECTION 2: ACCESS CONTROL (High-Performance)
        // ==============================================================================

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static LicenseTier GetCurrentTier() => _state.Tier;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsAdmin() => _state.IsAdmin;

        /// <summary>
        /// Fast check if a table is allowed for the current user.
        /// Uses numeric weight comparison.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool CanOpenTable(LicenseTier requiredTier, bool isActive)
        {
            if (!isActive) return false;

            var local = _state; // snapshot isolation
            bool allowed = local.Weight >= (int)requiredTier;

            // Log only on failure (and keep it debug-level)
            if (!allowed)
                _logger?.LogDebug($"Access denied: Required={requiredTier}, UserTier={local.Tier}", SourceName);

            return allowed;
        }

        /// <summary>
        /// Check column permission (called frequently).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsColumnAllowed(LicenseTier requiredTier, bool isVisible)
        {
            if (!isVisible) return false;
            return _state.Weight >= (int)requiredTier;
        }

        /// <summary>
        /// Validates if a Data Source is compatible with user's region and license.
        /// </summary>
        public static bool CanSyncSource(LicenseTier requiredTier, string sourceRegion, bool isActive)
        {
            if (!isActive) return false;

            var local = _state;

            // 1) License check
            if (local.Weight < (int)requiredTier) return false;

            // 2) Region check
            return IsRegionAllowedInternal(local, sourceRegion);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsRegionAllowedInternal(ContextSnapshot state, string sourceRegion)
        {
            // Null/empty means "no region restriction"
            if (string.IsNullOrWhiteSpace(sourceRegion)) return true;

            string cleanSource = sourceRegion.Trim().ToUpperInvariant();
            if (cleanSource.Length == 0) return true;

            // Global sources are available to everyone
            if (string.Equals(cleanSource, "GLOBAL", StringComparison.Ordinal))
                return true;

            // Admins or Global Users bypass regional restrictions
            if (state.IsAdmin || state.IsUserGlobal)
                return true;

            // Ordinal comparison for maximum speed
            return string.Equals(cleanSource, state.Region, StringComparison.Ordinal);
        }
    }
}
