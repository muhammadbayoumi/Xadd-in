/* ========================================================================================================
 * FILE: Assets.cs
 * NAMESPACE: mbiXaddin.Core.Assets
 * --------------------------------------------------------------------------------------------------------
 * The contract for MANAGED DATA ASSETS — files the add-in needs but does not ship inside the installer.
 *
 * WHY THIS EXISTS. The country dataset alone is 5 MB across four versions. Shipping data in the package
 * means every fix to that data needs a new release, and every install pays for data most users never
 * open. Icons already solved this: a manifest names the files, the client compares versions on startup
 * and fetches only what changed. This is the same idea for data.
 *
 * SEPARATE FROM ICONS ON PURPOSE — and the resemblance is a WAY OF WORKING, not a relationship.
 * This channel was asked for as "like the icon one". That meant the same shape of solution, NOT the two
 * being joined, and NOT this growing into a copy of IconService. Stated by the owner, and recorded here
 * because a reviewer reading the two side by side reliably mistakes the resemblance for duplication —
 * one already filed it as critical duplication, and it was refuted.
 *
 *   Alike, in what the feature DOES (not in code):
 *     - a JSON manifest naming the files
 *     - fetching those files onto the user's machine
 *     - checking at startup that what is installed matches what is published
 *     - a button that, on click, re-checks and reports what it found
 *
 *   Different, and the difference is the whole point:
 *     - IconService does one MORE job — it renders the images and distributes them to the ribbon
 *       controls. That is why it is ~1700 lines. None of it applies to a JSON dataset.
 *     - This channel is delivery only. Whatever reads a downloaded file is a separate feature, and
 *       may not exist yet. An unconsumed asset is a normal state here.
 *
 * So: two entirely separate buttons, two entirely separate services. They share HTTP and storage through
 * the services they both call, never through a common owner. The version-compare logic is written twice
 * on purpose — that duplication is the price of letting a data fix never force an icon re-check.
 *
 * The one genuine exception today is IconPathGuard.TryResolveWithin, used here for the traversal check.
 * It is a path guard with nothing icon-specific about it and belongs in Core.Paths; the move is tracked
 * in issue #18. Nothing else in this namespace may depend on Infrastructure.Icon.
 *
 * (The Assets BUTTON's own icon is served by IconService through icons_map.json. That is the icon system
 * doing its job for a ribbon control, exactly as it does for every other button — not a coupling.)
 *
 * KEYS, NOT FILENAMES. A consumer asks for "countries" and the manifest decides which file that is
 * today. That is what makes countriesV4 → countriesV5 a manifest edit rather than a code change, and it
 * is why the version number lives in the file name rather than in the caller.
 * ======================================================================================================== */

using Newtonsoft.Json;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace mbiXaddin.Core.Assets
{
    /// <summary>
    /// Lifecycle of the asset delivery channel, surfaced through <c>AddinSnapshot</c> and read by
    /// <c>AssetButtonView.From</c>. Every member exists because <see cref="AssetSyncResult.Status"/>
    /// can produce it — that, not symmetry with <c>IconSyncStatus</c>, is why the set is this size.
    /// The icon enum is a useful cross-reference, not the specification: it carries a Syncing member
    /// this one does not, because icons report per-file progress and this channel has no such phase.
    ///
    /// Declared here rather than in AddinState.cs for the same reason IconSyncStatus lives in
    /// IconDomain.cs: AssetButtonView.From has to be testable, and no net8 test project linked
    /// AddinState.cs when this was written. UI.Tests links it since M1 part (b1).
    /// </summary>
    public enum AssetSyncStatus
    {
        /// <summary>No check has run yet this session. The version decides Ready vs. Unprovisioned.</summary>
        Idle,

        /// <summary>A check is in flight. The only status that disables the button.</summary>
        Checking,

        /// <summary>The pass finished and changed something — Downloaded and/or Failed are non-zero.</summary>
        Succeeded,

        /// <summary>Checked against the server; nothing to fetch.</summary>
        UpToDate,

        /// <summary>Nothing answered. The local copies stay in use, so this is not a failure.</summary>
        Offline,

        /// <summary>The check could not complete: the server refused, the manifest was malformed, or it threw.</summary>
        Error
    }

    /// <summary>One managed file: a stable key, the path it currently lives at, and how it is refreshed.</summary>
    public sealed class AssetItem
    {
        /// <summary>
        /// Stable name a consumer asks for — "countries". Never contains a version, so the file behind
        /// it can be replaced without touching a single caller.
        /// </summary>
        [JsonProperty("Key")] public string Key { get; set; }

        /// <summary>Path under the assets root and under the remote base, e.g. "countries/countriesV4.json".</summary>
        [JsonProperty("FileName")] public string FileName { get; set; }

        /// <summary>Re-download on every check even when the manifest version has not moved.</summary>
        [JsonProperty("ForceRefresh")] public bool ForceRefresh { get; set; }

        /// <summary>Optional human note. Ignored by the client; it exists so the manifest can explain itself.</summary>
        [JsonProperty("Description")] public string Description { get; set; }
    }

    /// <summary>The remote manifest: one version line and the files it covers.</summary>
    public sealed class AssetManifest
    {
        /// <summary>
        /// Bumped whenever any listed file changes. A single string compare decides whether this
        /// machine needs to fetch anything at all, so a no-change startup costs one small request.
        /// </summary>
        [JsonProperty("Version")] public string Version { get; set; }

        [JsonProperty("Assets")] public List<AssetItem> Assets { get; set; } = new List<AssetItem>();
    }

    /// <summary>
    /// When the manifest read from disk at startup may be installed.
    ///
    /// <para>
    /// The startup read is fire-and-forget, so on a slow disk it can finish AFTER the network sync has
    /// already installed a newer manifest. The install used to be unconditional, so the older file
    /// silently replaced the newer one and the user saw a previous version's asset list — no error, no
    /// log line, nothing failed. A wrong answer that is believed.
    /// </para>
    /// <para>
    /// The rule is NOT "install whichever is newer". <see cref="AssetManifest.Version"/> is a free-form
    /// string ("7Aug2026-b") compared only for equality; there is no ordering to appeal to, and
    /// inventing one would decide wrongly the first time the format changed. Priming is by definition
    /// what you do when nothing is loaded yet — and a file on disk can never be fresher than a sync that
    /// just wrote that same file.
    /// </para>
    /// </summary>
    public static class AssetManifestPolicy
    {
        public static bool ShouldPrimeFromDisk(AssetManifest current, AssetManifest fromDisk)
            => fromDisk != null && current == null;
    }

    /// <summary>What a check actually did — enough for a button caption and a log line.</summary>
    /// <summary>What a single pass did to a single file. Ordered as the manifest lists them.</summary>
    public enum AssetFileState
    {
        /// <summary>Fetched this pass — the rows the user is actually here to see.</summary>
        Downloaded,
        /// <summary>Already present at the right version; nothing was written.</summary>
        AlreadyCurrent,
        /// <summary>The fetch was attempted and did not succeed. The previous copy is untouched.</summary>
        Failed
    }

    /// <summary>One file's outcome, carried on <see cref="AssetSyncResult"/> for the UI to list.</summary>
    public sealed class AssetFileOutcome
    {
        /// <summary>Path under the assets root, e.g. "countries/countriesV4.json".</summary>
        public string FileName { get; set; }

        public AssetFileState State { get; set; }

        /// <summary>Why it failed, when it did. Null otherwise.</summary>
        public string Error { get; set; }

        /// <summary>When this machine first observed the file arriving. Null when it was already here.</summary>
        public System.DateTime? FirstSeenUtc { get; set; }

        /// <summary>When a check last found it present and correct — always set once a pass has run.</summary>
        public System.DateTime? LastConfirmedUtc { get; set; }
    }

    public sealed class AssetSyncResult
    {
        public bool Success { get; set; }
        public bool Offline { get; set; }
        public int Downloaded { get; set; }
        public int Failed { get; set; }
        public int UpToDate { get; set; }
        public string LocalVersion { get; set; }
        public string RemoteVersion { get; set; }
        public string FailReason { get; set; }

        /// <summary>
        /// The request was REFUSED because a check was already in flight — it did not run at all.
        ///
        /// Distinct from every other outcome, and the distinction is the point: the single-flight branch
        /// used to return Success=true with the stale version, which is indistinguishable from "checked,
        /// nothing to do". It also returns BEFORE publishing Checking, so the button never changed and
        /// the click produced no state, no text and no dialog — a dead button, with only a Debug line
        /// that Release strips. Callers must not report this as a completed check.
        /// </summary>
        public bool AlreadyRunning { get; set; }

        /// <summary>
        /// What happened to each file, in manifest order. The counts answer HOW MANY; a user who has
        /// just had files replaced under them wants to know WHICH, and nothing else in the system can
        /// reconstruct that after the fact.
        ///
        /// Never null — an empty list means the pass never got as far as looking at a file.
        /// </summary>
        public System.Collections.Generic.List<AssetFileOutcome> Files { get; }
            = new System.Collections.Generic.List<AssetFileOutcome>();

        /// <summary>True when the check ran and found nothing to do — the common case.</summary>
        public bool NoChanges => Success && !AlreadyRunning && Downloaded == 0 && Failed == 0;

        /// <summary>
        /// The one outcome-to-status ladder. It lives on the result rather than in the command so the
        /// state the service publishes and the line it logs cannot drift apart — <see cref="ToString"/>
        /// reads it too.
        ///
        /// A partial failure is Succeeded carrying Failed &gt; 0, not Error: files did move, and the
        /// caption branches on the count. Error is reserved for "the check itself did not complete".
        /// </summary>
        public AssetSyncStatus Status =>
              !Success ? AssetSyncStatus.Error
            : Offline ? AssetSyncStatus.Offline
            : NoChanges ? AssetSyncStatus.UpToDate
            : AssetSyncStatus.Succeeded;

        public override string ToString()
        {
            switch (Status)
            {
                case AssetSyncStatus.Error: return $"Assets: failed — {FailReason}";
                case AssetSyncStatus.Offline: return "Assets: offline, using local copies";
                case AssetSyncStatus.UpToDate: return $"Assets: up to date (v{LocalVersion})";
                default:
                    return $"Assets: {Downloaded} downloaded, {Failed} failed (v{LocalVersion} → v{RemoteVersion})";
            }
        }
    }

    /// <summary>
    /// Fetches and tracks the managed data assets. Every method is safe to call offline: the local copy
    /// is always the answer, and a failed check just leaves it as it was.
    /// </summary>
    public interface IAssetService
    {
        /// <summary>
        /// Loads the local manifest so <see cref="TryGetAssetPath"/> can answer. No network. Called
        /// during startup, before the check.
        /// </summary>
        Task InitializeAsync(CancellationToken ct = default);

        /// <summary>
        /// Compares the remote manifest version against the local one and downloads what changed.
        /// Intended for a background startup pass and for the toolbar button.
        /// </summary>
        Task<AssetSyncResult> CheckAndDownloadAsync(bool force = false, CancellationToken ct = default);

        /// <summary>
        /// Full path to a managed asset by KEY, or false when the manifest does not name it or the file
        /// has not been downloaded yet. Consumers must handle false — that is the offline first-run case.
        /// </summary>
        bool TryGetAssetPath(string key, out string fullPath);

        /// <summary>Version of the local manifest, or null before the first successful download.</summary>
        string LocalVersion { get; }
    }
}
