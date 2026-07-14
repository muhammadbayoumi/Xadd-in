/* ========================================================================================================
 * FILE: SyncRequest.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * Immutable, typed description of ONE sync the SyncManager coordinator should run (defect #10). Replaces
 * the divergent entry points (RunAsync vs SyncEntityAsync, each with its own ad-hoc pre-flight) with a
 * single request object built by intent-named factories. SyncManager.ExecuteAsync is the sole owner of
 * single-flight + the shared pre-flight (network probe / license re-check) + dispatch.
 *
 * Dependency-free (primitives only) so the factory→flags mapping is exhaustively unit-testable, mirroring
 * IngestionSkipPolicy / MetadataFreshnessPolicy / ReconciliationGate.
 * ======================================================================================================== */

namespace mbiXaddin.Infrastructure.Services
{
    /// <summary>Whether the run is a full sync of every entity or a single "Update Table" entity sync.</summary>
    public enum SyncKind
    {
        FullSync = 0,
        Entity = 1
    }

    /// <summary>
    /// Immutable request describing what to sync and which pre-flight steps to run. Built via the
    /// intent-named factories below — never mutated after construction.
    /// </summary>
    public sealed class SyncRequest
    {
        public SyncKind Kind { get; }

        /// <summary>Target entity for <see cref="SyncKind.Entity"/>; null for a full sync.</summary>
        public string EntityKey { get; }

        /// <summary>User-initiated (manual click) vs background (boot/reconnect). Gates the pre-flight.</summary>
        public bool IsUserAction { get; }

        /// <summary>Fetch metadata LIVE this run (defect #5) rather than serving the 24h TTL cache.</summary>
        public bool ForceMetaRefresh { get; }

        /// <summary>Run an active network probe before dispatch (refreshes connectivity state).</summary>
        public bool ProbeNetwork { get; }

        /// <summary>Re-verify the license tier online before dispatch, so a tier change is picked up.</summary>
        public bool RecheckLicense { get; }

        private SyncRequest(
            SyncKind kind, string entityKey, bool isUserAction,
            bool forceMetaRefresh, bool probeNetwork, bool recheckLicense)
        {
            Kind = kind;
            EntityKey = entityKey;
            IsUserAction = isUserAction;
            ForceMetaRefresh = forceMetaRefresh;
            ProbeNetwork = probeNetwork;
            RecheckLicense = recheckLicense;
        }

        /// <summary>
        /// Background full sync (boot / reconnect): metadata LIVE (defect #5), no user-facing pre-flight
        /// (no probe/re-check — the caller already reacts to connectivity events).
        /// </summary>
        public static SyncRequest Startup() =>
            new SyncRequest(SyncKind.FullSync, null, isUserAction: false,
                forceMetaRefresh: true, probeNetwork: false, recheckLicense: false);

        /// <summary>
        /// Full sync. A user-initiated run does the pre-flight (probe + license re-check) unless
        /// <paramref name="includePreflight"/> is false — DataCommand opts out because it runs its own
        /// UI-rich pre-flight (offline dialog, license status) before delegating.
        /// </summary>
        public static SyncRequest FullSync(
            bool isUserAction, bool forceMetaRefresh = true, bool includePreflight = true) =>
            new SyncRequest(SyncKind.FullSync, null, isUserAction, forceMetaRefresh,
                probeNetwork: includePreflight && isUserAction,
                recheckLicense: includePreflight && isUserAction);

        /// <summary>
        /// Per-entity sync ("Update Table"). A user-initiated run gets the SAME pre-flight as a full user
        /// sync (defect #10) so it can pick up a tier change instead of ingesting at a stale tier.
        /// Metadata is always fetched live first so the entity lookup sees the newest published version.
        /// </summary>
        public static SyncRequest Entity(string entityKey, bool isUserAction = true) =>
            new SyncRequest(SyncKind.Entity, entityKey, isUserAction,
                forceMetaRefresh: true,
                probeNetwork: isUserAction, recheckLicense: isUserAction);
    }
}
