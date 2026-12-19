// SyncStatus.cs — the single source of truth for the _SYS_SYNC_STATE.SYNC_STATUS token vocabulary.
// These strings are PRODUCED by the sync/ingestion writers and CONSUMED by the ribbon + ETL display
// (badge/dot/icon). Before this, the same literals were hand-typed at ~30 sites across producers and
// consumers, so a typo was undetectable and a producer could emit a token no consumer maps (silently
// rendering the default badge). Referencing these consts makes the set discoverable and compiler-checked.
// Values are the persisted DB strings — DO NOT change them without a data migration.

using System;
using System.Collections.Generic;
using System.Linq;

namespace mbiXaddin.Core.Constants
{
    public static class SyncStatus
    {
        // ── Entity/source statuses (surfaced in the ribbon + ETL Inspector) ──
        public const string Synced = "SYNCED";
        public const string Teaser = "TEASER";
        public const string NeverSynced = "NEVER_SYNCED";
        public const string SchemaCreated = "SCHEMA_CREATED";
        public const string SchemaRebuilt = "SCHEMA_REBUILT";
        public const string Partial = "PARTIAL";
        public const string Failed = "FAILED";

        // ── Internal marker rows ("_"-prefixed keys, never shown as an entity badge) ──
        public const string LicenseProof = "LICENSE_PROOF";
        public const string LicenseCheck = "LICENSE_CHECK";
        public const string RegionCheck = "REGION_CHECK";

        /// <summary>
        /// Has a table's data ever arrived? True when any of its _SYS_SYNC_STATE statuses is Synced or
        /// Teaser, the two that data ingestion writes when a sync lands (#279).
        /// </summary>
        public static bool DataArrived(IEnumerable<string> statuses)
        {
            if (statuses == null) return false;
            return statuses.Any(s =>
                string.Equals(s, Synced, StringComparison.OrdinalIgnoreCase)
                || string.Equals(s, Teaser, StringComparison.OrdinalIgnoreCase));
        }
    }
}
