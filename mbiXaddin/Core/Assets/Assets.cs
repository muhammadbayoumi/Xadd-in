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
 * SEPARATE FROM ICONS ON PURPOSE. Same capability, own manifest, own folder, own version line, own
 * button. An icon set and a data set have nothing to say to each other, and coupling them would mean a
 * data fix forces an icon re-check and vice versa. What they DO share is HTTP, storage and the traversal
 * guard, reached through the services they both call rather than through a common owner. The
 * version-compare logic is NOT shared — each side writes its own, which is the deliberate cost of
 * keeping them independent.
 *
 * KEYS, NOT FILENAMES. A consumer asks for "countries" and the manifest decides which file that is
 * today. That is what makes countriesV4 → countriesV5 a manifest edit rather than a code change, and it
 * is why the version number lives in the file name rather than in the caller.
 * ======================================================================================================== */

using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace mbiXaddin.Core.Assets
{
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

    /// <summary>What a check actually did — enough for a button caption and a log line.</summary>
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

        /// <summary>True when the check ran and found nothing to do — the common case.</summary>
        public bool NoChanges => Success && Downloaded == 0 && Failed == 0;

        public override string ToString()
            => !Success ? $"Assets: failed — {FailReason}"
             : Offline ? "Assets: offline, using local copies"
             : NoChanges ? $"Assets: up to date (v{LocalVersion})"
             : $"Assets: {Downloaded} downloaded, {Failed} failed (v{LocalVersion} → v{RemoteVersion})";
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

        /// <summary>Raised after a check changes something, so the UI can refresh its caption.</summary>
        event Action Changed;
    }
}
