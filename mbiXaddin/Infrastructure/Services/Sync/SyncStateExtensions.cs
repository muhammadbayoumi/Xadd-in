/* ========================================================================================================
 * FILE: SyncStateExtensions.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * Cross-cutting reads over a SyncStateRecord that couple it to the licensing model. Kept OUT of the DB-layer
 * SyncStateRecord type (LocalDbTypes.cs) on purpose: that type is a plain persistence DTO and is compiled by
 * SyncDb.Tests, which has no licensing/Newtonsoft references — so this parse lives here instead, next to its
 * ingestion/sync consumers (DRY audit finding A). Pure and never throws.
 * ======================================================================================================== */

using System;
using mbiXaddin.Core.Licensing;
using mbiXaddin.Infrastructure.Database;

namespace mbiXaddin.Infrastructure.Services
{
    internal static class SyncStateExtensions
    {
        /// <summary>
        /// The stored <see cref="SyncStateRecord.UserTier"/> parsed to its license-tier weight, or null when
        /// the record/tier is unset or unparseable (callers treat null as Free/0). The single home for the
        /// "stored tier string → weight" parse that was copied verbatim across the ingestion re-sync gate,
        /// its pre-scan, and SyncManager's pending scan. Case-insensitive.
        /// </summary>
        public static int? TierWeight(this SyncStateRecord state)
            => state != null
               && !string.IsNullOrEmpty(state.UserTier)
               && Enum.TryParse(state.UserTier, true, out LicenseTier t)
                ? (int?)(int)t
                : null;
    }
}
