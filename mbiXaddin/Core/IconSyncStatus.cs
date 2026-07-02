// IconSyncStatus.cs — the icon-sync lifecycle status enum, extracted from AddinState.cs.
//
// Kept in its OWN dependency-free file (same namespace, mbiXaddin.Core) so the pure icon decision
// logic that consumes it — IconApplicationPolicy — can be <Compile Include>-linked into the net8
// test projects, exactly like Core/Logging/Severity.cs and Infrastructure/Pipeline/PipelineEventType.cs.
// AddinState.cs itself is not linkable (it pulls in Licensing/Infrastructure usings), so this enum
// had to live apart from it to be testable.

namespace mbiXaddin.Core
{
    /// <summary>
    /// Lifecycle status of the icon synchronization engine, surfaced through <c>AddinSnapshot</c>
    /// and consumed by <c>IconApplicationPolicy</c> and <c>IconCommand</c>.
    /// </summary>
    public enum IconSyncStatus
    {
        /// <summary>No sync has run yet this session.</summary>
        Idle,

        /// <summary>Contacting the remote manifest to compare versions.</summary>
        Checking,

        /// <summary>Downloading icon assets.</summary>
        Syncing,

        /// <summary>A sync just completed and downloaded a new icon set.</summary>
        Succeeded,

        /// <summary>The last sync attempt failed.</summary>
        Error,

        /// <summary>Local icons are already current with the remote manifest.</summary>
        UpToDate
    }
}
