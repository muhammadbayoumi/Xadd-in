using System;
using System.Collections.Generic;
using System.Linq;

namespace mbiXaddin.Infrastructure.Icon
{
    // ════════════════════════════════════════════════════════════════════════════
    // Decision 10-A — pure, testable extraction of the download-set building logic that used to be
    // inlined in IconService.SyncIconsInBackgroundAsync.
    //
    // Given a manifest, produces the ORDERED, de-duplicated list of assets to download:
    //   1. each control's default FileName,
    //   2. every StateIcons variant (Online/Offline/Premium/…),
    //   3. any extra PreloadAssets,
    // de-duplicated by file name (case-insensitive) — first occurrence wins, order preserved.
    //
    // Behaviour is identical to the original inline loop; only the counts are now surfaced so the
    // caller can log exactly as before.
    // ════════════════════════════════════════════════════════════════════════════
    public sealed class IconDownloadPlan
    {
        /// <summary>Ordered, de-duplicated assets to download.</summary>
        public IReadOnlyList<IconMapItem> Items { get; }

        /// <summary>Distinct non-empty FileName values across the manifest's Icons list.</summary>
        public int DistinctManifestFiles { get; }

        /// <summary>Icons entries that shared a FileName already seen (Icons.Count - DistinctManifestFiles).</summary>
        public int DuplicatesRemoved { get; }

        /// <summary>How many items the StateIcons + PreloadAssets expansion added beyond the distinct manifest files.</summary>
        public int ExpandedBeyondManifest { get; }

        /// <summary>The PreloadAssets file names that were actually queued (post-dedup), in order.</summary>
        public IReadOnlyList<string> PreloadQueuedFiles { get; }

        public IconDownloadPlan(
            IReadOnlyList<IconMapItem> items,
            int distinctManifestFiles,
            int duplicatesRemoved,
            int expandedBeyondManifest,
            IReadOnlyList<string> preloadQueuedFiles)
        {
            Items = items;
            DistinctManifestFiles = distinctManifestFiles;
            DuplicatesRemoved = duplicatesRemoved;
            ExpandedBeyondManifest = expandedBeyondManifest;
            PreloadQueuedFiles = preloadQueuedFiles;
        }
    }

    public static class IconSyncPlanner
    {
        /// <summary>
        /// Builds the ordered, de-duplicated download plan for a manifest. Null-safe: a null config
        /// or null Icons list yields an empty plan.
        /// </summary>
        public static IconDownloadPlan BuildDownloadPlan(IconConfig config)
        {
            var items = new List<IconMapItem>();
            var preloadQueued = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var icons = config?.Icons;
            if (icons != null)
            {
                foreach (var item in icons)
                {
                    if (item == null) continue;

                    if (!string.IsNullOrEmpty(item.FileName) && seen.Add(item.FileName))
                        items.Add(new IconMapItem { FileName = item.FileName, ForceRefresh = item.ForceRefresh });

                    if (item.StateIcons != null)
                    {
                        foreach (var stateFileName in item.StateIcons.Values)
                        {
                            if (!string.IsNullOrEmpty(stateFileName) && seen.Add(stateFileName))
                                items.Add(new IconMapItem { FileName = stateFileName, ForceRefresh = item.ForceRefresh });
                        }
                    }
                }
            }

            if (config?.PreloadAssets != null)
            {
                foreach (var assetFile in config.PreloadAssets)
                {
                    if (!string.IsNullOrEmpty(assetFile) && seen.Add(assetFile))
                    {
                        items.Add(new IconMapItem { FileName = assetFile, ForceRefresh = config.ForceRefresh });
                        preloadQueued.Add(assetFile);
                    }
                }
            }

            int distinctManifestFiles = icons?
                .Select(x => x?.FileName)
                .Where(f => !string.IsNullOrEmpty(f))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count() ?? 0;

            int manifestCount = icons?.Count ?? 0;
            int duplicatesRemoved = manifestCount - distinctManifestFiles;
            int expandedBeyondManifest = items.Count - distinctManifestFiles;

            return new IconDownloadPlan(
                items,
                distinctManifestFiles,
                duplicatesRemoved,
                expandedBeyondManifest,
                preloadQueued);
        }
    }
}
