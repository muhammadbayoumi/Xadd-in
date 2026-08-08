/* ========================================================================================================
 * FILE: AssetHistory.cs
 * NAMESPACE: mbiXaddin.Core.Assets
 * --------------------------------------------------------------------------------------------------------
 * When each reference file first arrived on this machine, and when it was last confirmed still current.
 *
 * WHY A SIDE-CAR AND NOT THE MANIFEST. The local manifest is a byte copy of what the server published —
 * PersistManifestAsync writes the raw response — so anything the CLIENT learns has nowhere to live in it
 * and would be erased by the next successful check. These two dates are client knowledge: the server has
 * no idea when a particular machine first received a file.
 *
 * WHY "FIRST SEEN" IS ONLY SET ON A DOWNLOAD. A file already sitting on disk when this feature shipped
 * has no recorded history, and there is no honest way to invent one: the filesystem cannot supply it
 * either, because a download overwrites LastWriteTime and Windows sometimes INHERITS CreationTime when a
 * file is replaced by the same name — it would report a date that is confidently wrong. So the field
 * stays null and the UI shows a dash until the file is genuinely fetched, at which point the date is
 * real. Owner's decision: a blank that is true beats a number that looks right.
 *
 * "Last confirmed" has no such problem — a check happening NOW is a fact, so it is recorded on the first
 * pass for every file, downloaded or not.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace mbiXaddin.Core.Assets
{
    /// <summary>What this machine knows about one file's life, as opposed to its contents.</summary>
    public sealed class AssetFileHistory
    {
        /// <summary>UTC of the first download this machine actually performed. Null = never observed arriving.</summary>
        [JsonProperty("FirstSeenUtc")] public DateTime? FirstSeenUtc { get; set; }

        /// <summary>UTC of the most recent check that found this file present and correct.</summary>
        [JsonProperty("LastConfirmedUtc")] public DateTime? LastConfirmedUtc { get; set; }
    }

    /// <summary>
    /// The per-file history for every reference file, keyed by the manifest's FileName. Pure: it knows
    /// nothing about disks or clocks, so the caller passes the time and the tests can pass their own.
    /// </summary>
    public sealed class AssetHistory
    {
        [JsonProperty("Files")]
        public Dictionary<string, AssetFileHistory> Files { get; set; }
            = new Dictionary<string, AssetFileHistory>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Records that a check just looked at this file.
        /// </summary>
        /// <param name="downloaded">
        /// True when the file was actually fetched this pass. Only a real download may set FirstSeenUtc,
        /// and only the FIRST one — a later re-download is a new version of a file that was already here,
        /// not a first arrival.
        /// </param>
        public void Record(string fileName, bool downloaded, DateTime nowUtc)
        {
            if (string.IsNullOrWhiteSpace(fileName)) return;

            if (!Files.TryGetValue(fileName, out var entry) || entry == null)
            {
                entry = new AssetFileHistory();
                Files[fileName] = entry;
            }

            // A check that reaches a file is confirmation, whether or not anything moved.
            entry.LastConfirmedUtc = nowUtc;

            if (downloaded && !entry.FirstSeenUtc.HasValue)
                entry.FirstSeenUtc = nowUtc;
        }

        /// <summary>Never returns null, so a caller never has to guard before reading the two dates.</summary>
        public AssetFileHistory For(string fileName)
        {
            if (!string.IsNullOrWhiteSpace(fileName) &&
                Files.TryGetValue(fileName, out var entry) && entry != null)
                return entry;

            return new AssetFileHistory();
        }

        /// <summary>
        /// Drops files the manifest no longer lists, so the side-car cannot grow forever as the asset set
        /// changes. Called after a successful pass, when the live set is known to be complete.
        /// </summary>
        public void Prune(IEnumerable<string> liveFileNames)
        {
            if (liveFileNames == null) return;

            var live = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var n in liveFileNames)
                if (!string.IsNullOrWhiteSpace(n)) live.Add(n);

            if (live.Count == 0) return;   // an empty manifest is a failed read, not an empty asset set

            var doomed = new List<string>();
            foreach (var key in Files.Keys)
                if (!live.Contains(key)) doomed.Add(key);

            foreach (var key in doomed) Files.Remove(key);
        }

        /// <summary>
        /// "08 Aug 2026" / "—" for a date this machine never observed. One formatter, so the two columns
        /// and any future consumer cannot drift apart.
        /// </summary>
        public static string Format(DateTime? utc)
            => utc.HasValue
                ? utc.Value.ToLocalTime().ToString("dd MMM yyyy", System.Globalization.CultureInfo.InvariantCulture)
                : "—";
    }
}
