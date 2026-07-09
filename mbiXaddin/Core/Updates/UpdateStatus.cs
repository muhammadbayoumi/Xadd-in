// UpdateStatus.cs — the Update lane's status enum. Kept in its own dependency-free file (namespace
// mbiXaddin.Core, unchanged) so it can be file-linked into the net8 test projects — the same reason
// IconSyncStatus lives in IconDomain.cs. AddinState.cs pulls in Infrastructure usings that make it
// un-linkable, which previously blocked unit-testing the snapshot→phase resolver (13A).

namespace mbiXaddin.Core
{
    // UpToDate: a live check genuinely SUCCEEDED and found no newer version. Kept distinct from Idle,
    // which now means "not verified this session" (never checked, server unreachable, version
    // unresolved, or a reset) — so the button never claims "Up to Date" without a real verification.
    public enum UpdateStatus { Idle, Checking, UpdateAvailable, Installing, Error, RestartRequired, UpToDate }
}
