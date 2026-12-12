// IconDomain.cs — ALL pure, dependency-free icon-system logic in one cohesive file.
//
// Consolidates (High Cohesion, per review restructure 2026-07-02):
//   • IconSyncStatus            — the sync lifecycle enum (namespace mbiXaddin.Core; extracted from
//                                 AddinState.cs when that file could not be linked for tests).
//   • IconApplicationPolicy     — WHEN should the ribbon re-apply icons (Phase 2/3 decision engine,
//                                 incl. HOTFIX 2/3 semantics).
//   • IconButtonPolicy          — enabled/terminal-state rules for the "Sync Icons" button (7-A/11-A).
//   • IconPathGuard             — path-traversal defense for manifest-supplied file names (1-A).
//   • IconConfig / IconMapItem  — the icons_map.json manifest models.
//   • IconSyncPlanner           — the ordered, de-duplicated download-set builder (10-A).
//
// Everything here is intentionally free of VSTO/WinForms/GDI+ dependencies so the whole file is
// <Compile Include>-linked into tests/Icon.Tests (net8) as a single line. Do NOT add Office/Forms
// usings to this file — that would break the test link. VSTO-coupled icon code lives in
// IconService.cs and RibbonControlAccessor.cs.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using mbiXaddin.Core;
using Newtonsoft.Json;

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

        /// <summary>Local icons are already current with the remote manifest (server-verified).</summary>
        UpToDate,

        /// <summary>
        /// Cached icons are applied and displayed, but they were NOT verified against the server this
        /// attempt (offline, repository unreachable, or first boot from local cache). Behaves like
        /// UpToDate for apply/ready, but the button honestly reads "Cached Icons" instead of claiming
        /// a completed server sync.
        /// </summary>
        Cached
    }
}

namespace mbiXaddin.Infrastructure.Icon
{
    // ════════════════════════════════════════════════════════════════════════════
    // IconApplicationPolicy — PHASE 2 (Decision 1-B) — FINAL VERSION (hotfix2 + hotfix3)
    //
    // HOTFIX 2 (post-test): NoChange decisions used to carry default/null tracked
    //          state, which HandleIconStateTransition unconditionally wrote to its
    //          guards → clobbered the real Succeeded/UpToDate + version, causing
    //          spurious re-applies on the next event. Added UpdateTrackedState
    //          flag; NoChange now explicitly says "don't update the guards".
    //
    // HOTFIX 3 (post-test): UpToDate → Checking → UpToDate (same version) used to
    //          trigger a full re-apply because wasReady dropped false during the
    //          intermediate state. Now: if we're returning to UpToDate with the
    //          exact version we already applied, it's a no-op — eliminates the
    //          3 redundant audits per manual-sync-that-finds-nothing.
    // ════════════════════════════════════════════════════════════════════════════

    public readonly struct IconApplyDecision
    {
        public bool ShouldApply { get; }
        public IconSyncStatus NewTrackedStatus { get; }
        public string NewTrackedVersion { get; }
        public string Reason { get; }

        /// <summary>
        /// True when the caller SHOULD write NewTrackedStatus / NewTrackedVersion
        /// to its guards. False means "leave the guards untouched" — used by
        /// NoChange decisions that would otherwise clobber known-good values
        /// with default(IconSyncStatus) / null.
        /// </summary>
        public bool UpdateTrackedState { get; }

        public IconApplyDecision(
            bool shouldApply,
            IconSyncStatus newTracked,
            string newVersion,
            string reason,
            bool updateTrackedState = true)
        {
            ShouldApply = shouldApply;
            NewTrackedStatus = newTracked;
            NewTrackedVersion = newVersion;
            Reason = reason;
            UpdateTrackedState = updateTrackedState;
        }

        public static IconApplyDecision NoChange(string reason)
            => new IconApplyDecision(
                shouldApply: false,
                newTracked: default,
                newVersion: null,
                reason: reason,
                updateTrackedState: false);   // ← preserve existing guards
    }

    /// <summary>
    /// Stateless decision engine. Given the previous tracked state and the new
    /// snapshot, decides whether the Ribbon should re-apply icons now.
    ///
    /// This replaces the buggy wasNotReady logic in the original
    /// HandleIconStateTransition by making intermediate states (Checking, Syncing)
    /// first-class: they're tracked so that the subsequent Succeeded transition
    /// is detected correctly.
    ///
    /// Idempotency guard: if the Ribbon already applied icons for this exact
    /// version while the state was Ready, we don't re-apply on duplicate events.
    /// </summary>
    /// <summary>What the ribbon may record about icons once its startup apply attempt is over.</summary>
    public readonly struct IconApplySeed
    {
        /// <summary>The status to track. Seeding a READY one the ribbon never painted is the defect.</summary>
        public IconSyncStatus Tracked { get; }

        /// <summary>The version considered applied, or null when nothing has been.</summary>
        public string AppliedVersion { get; }

        public IconApplySeed(IconSyncStatus tracked, string appliedVersion)
        {
            Tracked = tracked;
            AppliedVersion = appliedVersion;
        }
    }

    public static class IconApplicationPolicy
    {
        /// <summary>
        /// What the ribbon should record after ApplyInitialIcons, given whether that call ACTUALLY
        /// painted anything.
        ///
        /// <para>
        /// THE BUG THIS REPLACES. The ribbon used to seed both values straight from the state snapshot,
        /// on the assumption that a ready state meant ApplyInitialIcons had applied. The two are read at
        /// different instants and nothing connected them. The icon lane publishes its ready state from a
        /// background thread, and AddinState writes the snapshot synchronously under its lock — so if the
        /// prewarm finishes in the few milliseconds between the apply attempt and the seed, the ribbon
        /// records a version it never painted. Every route afterwards answers NoChange (the Cached /
        /// UpToDate branch of <see cref="Decide"/> keys on the tracked status alone), ApplyAndAuditIcons
        /// is never called again, and since it is the only painter of designer-declared controls, every
        /// large button stays blank for the session. Silently: the sole traces are two Debug lines.
        /// </para>
        /// <para>
        /// Today's disk render cache is what made it reachable — it collapsed the prewarm from 335-1054 ms
        /// to a few ms, moving its finish from safely after ribbon construction to inside it.
        /// </para>
        /// </summary>
        /// <param name="applied">
        /// Whether ApplyAndAuditIcons was actually called. NOT "were the icons ready" — that is the
        /// substitution that caused this.
        /// </param>
        public static IconApplySeed SeedAfterStartup(bool applied, IconSyncStatus stateNow, string versionNow)
            => applied
                ? new IconApplySeed(stateNow, versionNow)
                // Idle, not the observed state: a ready status closes the Cached/UpToDate branch on its
                // own, so recording the truthful-looking "Cached" here would suppress the very apply this
                // path is waiting for. Nothing was painted, so nothing is tracked.
                : new IconApplySeed(IconSyncStatus.Idle, null);

        /// <summary>
        /// Core decision. Called every time AddinState.Changed fires on the UI thread.
        /// </summary>
        /// <param name="previousTrackedStatus">
        /// Last icon status the Ribbon observed and acknowledged.
        /// Initialize to IconSyncStatus.Idle at construction time.
        /// </param>
        /// <param name="lastAppliedVersion">
        /// Manifest version that was last successfully applied to the Ribbon.
        /// null/empty means icons have never been applied yet.
        /// </param>
        /// <param name="currentStatus">Icon status in the new snapshot.</param>
        /// <param name="currentVersion">Manifest version in the new snapshot.</param>
        public static IconApplyDecision Decide(
            IconSyncStatus previousTrackedStatus,
            string lastAppliedVersion,
            IconSyncStatus currentStatus,
            string currentVersion)
        {
            // NOTE for anyone seeding these arguments: `previousTrackedStatus` alone closes the
            // Cached/UpToDate branch below, whatever the version says. Recording a ready status the
            // ribbon did not actually paint is therefore enough to kill every apply for the session.
            // See SeedAfterStartup.
            bool wasReady = IsReady(previousTrackedStatus);
            bool sameVersion = string.Equals(lastAppliedVersion, currentVersion,
                                              StringComparison.Ordinal)
                               && !string.IsNullOrEmpty(currentVersion);

            switch (currentStatus)
            {
                // ── Succeeded: new sync just completed ─────────────────────
                // Apply unless we've already applied THIS exact version while ready.
                case IconSyncStatus.Succeeded:
                    if (wasReady && sameVersion)
                        return IconApplyDecision.NoChange("Already applied this version (idempotency guard)");

                    return new IconApplyDecision(
                        shouldApply: true,
                        newTracked: IconSyncStatus.Succeeded,
                        newVersion: currentVersion,
                        reason: sameVersion
                            ? "Re-apply after transition through intermediate state"
                            : "New version downloaded");

                // ── UpToDate / Cached: reported on boot (cached) or post-check ─
                // Cached shares this path: it must APPLY the cached icons exactly like UpToDate (a
                // boot from cache sets Cached — without this the ribbon would never show its icons).
                // Only the tracked status differs, so the honest "Cached Icons" label survives.
                case IconSyncStatus.Cached:
                case IconSyncStatus.UpToDate:
                    if (wasReady)
                        return IconApplyDecision.NoChange("Already ready; UpToDate/Cached is a no-op");

                    // HOTFIX 3: if we came back from an intermediate state (Checking/Syncing)
                    // with the exact same version already applied, nothing changed on disk —
                    // no need to re-audit the ribbon. Common case: manual sync that ends in
                    // "Versions match, no ForceRefresh flagged".
                    if (sameVersion)
                        return IconApplyDecision.NoChange("Same version — no changes to apply");

                    return new IconApplyDecision(
                        shouldApply: true,
                        newTracked: currentStatus,
                        newVersion: currentVersion,
                        reason: "Initial apply from cached manifest");

                // ── Intermediate / terminal-non-ready states ──────────────────
                // Track the status so the next Ready transition is detected.
                // Preserve lastAppliedVersion — we haven't applied anything new.
                case IconSyncStatus.Checking:
                case IconSyncStatus.Syncing:
                case IconSyncStatus.Error:
                case IconSyncStatus.Idle:
                default:
                    return new IconApplyDecision(
                        shouldApply: false,
                        newTracked: currentStatus,
                        newVersion: lastAppliedVersion,   // unchanged
                        reason: $"Tracking intermediate state: {currentStatus}");
            }
        }

        /// <summary>
        /// Whether the given status means "icons are ready to be displayed".
        /// Kept public for tests and for callers that want to check readiness
        /// without invoking the full Decide().
        /// </summary>
        public static bool IsReady(IconSyncStatus status)
            => status == IconSyncStatus.Succeeded
               || status == IconSyncStatus.UpToDate
               || status == IconSyncStatus.Cached;
    }

    // ════════════════════════════════════════════════════════════════════════════
    // IconButtonPolicy — Decisions 11-A + 7-A: button-state logic for "Sync Icons".
    //
    // Extracted from IconCommand so the enabled/terminal-state rules can be unit-tested
    // (IconCommand depends on WinForms/VSTO). Operates on PRIMITIVES unpacked from AddinSnapshot.
    //
    // 7-A: ComputeEnabled honours the required-update block, so IconCommand is the SINGLE owner of
    // btnSyncIcons.Enabled — the previous split ownership (mbiXRibbon also wrote it, but ignored
    // `blocked` there vs here) is removed.
    // ════════════════════════════════════════════════════════════════════════════
    public static class IconButtonPolicy
    {
        /// <summary>
        /// Whether the "Sync Icons" button should be enabled.
        /// </summary>
        /// <param name="isBusy">
        /// The ICON lane has not finished its first pass yet (caller passes !IsIconReady). Named
        /// "isBusy" for history; it is NOT the snapshot's global IsBusy and must never be — gating this
        /// button on the whole pipeline is the coupling decision 7-A removed.
        /// </param>
        /// <param name="isIconBusy">The icon lane is actively Checking or Syncing.</param>
        /// <param name="isBlockedByRequiredUpdate">A mandatory update is blocking the whole UI.</param>
        public static bool ComputeEnabled(bool isBusy, bool isIconBusy, bool isBlockedByRequiredUpdate)
        {
            // A required update blocks the entire ribbon — the sync button included.
            if (isBlockedByRequiredUpdate)
                return false;

            // A check/sync in flight (or the icon lane still booting) disables the button REGARDLESS
            // of connectivity — this is what stops repeated clicks while a manual OFFLINE retry is
            // still probing. (The previous `!isOnline` fast-path returned true here even when a check
            // was in flight, so pressing the button offline never disabled it.) When idle, the button
            // stays enabled both online AND offline, so the user can always click to retry connectivity.
            return !isBusy && !isIconBusy;
        }

        /// <summary>
        /// A terminal state is one the sync machine can rest in — sync is no longer in-flight.
        /// </summary>
        public static bool IsTerminalState(IconSyncStatus state)
        {
            return state == IconSyncStatus.Succeeded
                || state == IconSyncStatus.UpToDate
                || state == IconSyncStatus.Cached
                || state == IconSyncStatus.Error
                || state == IconSyncStatus.Idle;
        }
    }

    // ════════════════════════════════════════════════════════════════════════════
    // IconPathGuard — Decision 1-A: path-traversal defense for icon downloads.
    //
    // The icon manifest (icons_map.json) is fetched from a remote endpoint. Its FileName values
    // were previously fed straight into Path.Combine(Paths.IconsDir, fileName) with no sanitization,
    // so a compromised/MITM'd manifest containing "..\..\..\evil.xll" could write OUTSIDE the icons
    // directory (arbitrary-file-write → potential auto-loaded add-in). This guard confines every
    // resolved path strictly inside the icons directory.
    // ════════════════════════════════════════════════════════════════════════════
    /// <summary>
    /// What makes two icon requests the SAME icon.
    ///
    /// <para>
    /// There were two answers to that question and they disagreed. The RAM cache keyed on whatever the
    /// caller spelled, while path resolution keyed on the basename — so `_library/EUROCODE/symbol.png`
    /// and `EUROCODE/symbol.png` were one file on disk and two entries in the cache: two renders, two
    /// permanent masters, and a prewarm that warmed a key the menus never asked for. Six such pairs
    /// existed in production, and their icons therefore rasterized ON THE UI THREAD every time a menu
    /// opened — the exact cost the prewarm was added to remove.
    /// </para>
    /// <para>
    /// IDENTITY IS THE MANIFEST-RELATIVE PATH, NOT THE BASENAME. It was the basename, on the stated
    /// grounds that "the path index is keyed by it, and collision resolution deletes duplicates so it
    /// stays unique" — which described the limitation rather than justified it. Two icons named
    /// plan.png in _library/GARB and _library/EUROCODE are two icons; under a basename identity they
    /// were one, and the library is organised in exactly those per-topic folders. The whole lookup
    /// layer moved to path keys with this, so the cache and the resolver still agree by construction.
    /// </para>
    /// <para>
    /// Deliberately still NOT the resolved ABSOLUTE path: resolving costs a File.Exists, and this key
    /// is read on the UI thread before any I/O is allowed.
    /// </para>
    /// </summary>
    public static class IconIdentity
    {
        /// <summary>
        /// The manifest-relative path reduced to one canonical spelling: separators unified, empty and
        /// "." segments dropped, cased down (Windows paths are case-insensitive, and a cache that thinks
        /// Bell.png and bell.png differ is a bug in a new spelling). Null when nothing is left.
        /// </summary>
        /// <remarks>
        /// ".." is deliberately NOT collapsed. <see cref="IconPathGuard"/> rejects traversal before any
        /// such file can exist, so folding it here would only invent a path nobody asked for — and it
        /// would let two different requests, one legal and one rejected, share a cache slot.
        /// </remarks>
        public static string NormalizeRelative(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName)) return null;

            // A trailing separator names a DIRECTORY, and a directory has no icon. Checked before the
            // segments are folded, because folding silently drops the empty last segment and would turn
            // "folder/" into the perfectly good-looking key "folder".
            string trimmed = fileName.Trim();
            if (trimmed.EndsWith("/", StringComparison.Ordinal) ||
                trimmed.EndsWith("\\", StringComparison.Ordinal)) return null;

            var canonical = new System.Text.StringBuilder(trimmed.Length);

            foreach (string raw in trimmed.Replace('\\', '/').Split('/'))
            {
                string part = raw.Trim();
                if (part.Length == 0 || part == ".") continue;   // "a//b.png", "./a.png", " a / b.png"

                if (canonical.Length > 0) canonical.Append('/');
                canonical.Append(part);
            }

            return canonical.Length == 0 ? null : canonical.ToString().ToLowerInvariant();
        }

        /// <summary>
        /// The RAM-cache key for a request. Two spellings of one file must produce one key, and two
        /// different files must never produce the same one.
        ///
        /// <para>
        /// This string is ALSO the file name of the on-disk render (see IconService.RenderCachePath), so
        /// it has to survive as a Windows file name. Sanitising a path into one is where naive schemes
        /// re-introduce the very collision they set out to fix — "a/b.png" and "a_b.png" both become
        /// "a_b.png" — so the sanitised text is only a readable prefix and a hash of the UNsanitised
        /// path carries the identity.
        /// </para>
        /// </summary>
        public static string CacheKey(string fileName, int size)
        {
            string relative = NormalizeRelative(fileName);
            if (relative == null) return null;

            return "UI_Icon_" + FileNameSafe(relative) + "_" + StableHash(relative) + "_" + size;
        }

        /// <summary>
        /// Every spelling that could legitimately refer to one file, longest first:
        /// <c>_library/eurocode/symbol.png</c> → itself, <c>eurocode/symbol.png</c>, <c>symbol.png</c>.
        ///
        /// <para>
        /// This is the half that a pure key cannot do. PreloadAssets declares
        /// <c>_library/EUROCODE/symbol.png</c> while the _SYS_RIBBON_CONTROLS rows declare
        /// <c>EUROCODE/symbol.png</c> — one file, two authors, two spellings — and treating those as two
        /// icons costs two renders, two permanent masters, and a prewarm that warms a key no menu ever
        /// asks for, so the icon rasterizes on the UI THREAD when the menu opens. The index registers
        /// every suffix, so both spellings resolve; the KEY is then built from the canonical path, so two
        /// genuinely different files never share a slot. Collapsing to the basename did the first job by
        /// giving up the second.
        /// </para>
        /// </summary>
        public static IEnumerable<string> Spellings(string normalizedRelative)
        {
            if (string.IsNullOrEmpty(normalizedRelative)) yield break;

            string rest = normalizedRelative;
            yield return rest;

            int cut;
            while ((cut = rest.IndexOf('/')) >= 0)
            {
                rest = rest.Substring(cut + 1);
                if (rest.Length > 0) yield return rest;
            }
        }

        /// <summary>Longest sanitised prefix kept in a key — the hash, not this, carries the identity.</summary>
        private const int MaxReadablePrefix = 48;

        /// <summary>
        /// A readable, Windows-safe rendering of the path. Lossy BY DESIGN: it exists so a human can
        /// recognise a file in the cache folder, and the hash beside it keeps the key unique.
        /// </summary>
        private static string FileNameSafe(string relative)
        {
            var safe = new System.Text.StringBuilder(relative.Length);

            foreach (char c in relative)
            {
                if (safe.Length >= MaxReadablePrefix) break;
                bool keep = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-' || c == '.';
                safe.Append(keep ? c : '_');
            }

            return safe.ToString();
        }

        /// <summary>
        /// FNV-1a, 32-bit, written out rather than taken from the runtime.
        ///
        /// <para>
        /// string.GetHashCode is randomised per process on .NET Core — this file is linked into a net8
        /// test project — so a key built on it would differ between runs. The on-disk render cache is
        /// looked up by this key across SESSIONS, so an unstable hash would silently turn every start
        /// into a cold one and leave the old files behind forever.
        /// </para>
        /// </summary>
        private static string StableHash(string text)
        {
            unchecked
            {
                uint hash = 2166136261;
                foreach (char c in text)
                {
                    hash ^= c;
                    hash *= 16777619;
                }
                return hash.ToString("x8", System.Globalization.CultureInfo.InvariantCulture);
            }
        }
    }

    /// <summary>
    /// When a bitmap already rendered to disk may be reused instead of decoded and resized again.
    ///
    /// <para>
    /// WHY THE CACHE EXISTS. Nothing rendered was ever persisted: the RAM cache is built empty on every
    /// launch, so all ~125 decode+resize operations ran again in every session, forever. That is
    /// 335-1054 ms on a fast desktop and around 2.4 s on the 2012 dual-core whose owner reported the
    /// add-in as hanging — paid on every single start, for work whose answer never changed. And the
    /// count is not fixed: every icon added makes it worse.
    /// </para>
    /// <para>
    /// WHY THE MANIFEST VERSION IS THE KEY. Reuse is safe only when the icon set is provably the same
    /// set, and the sync ALREADY treats Version equality as authoritative for exactly that — its fast
    /// path skips downloading anything when versions match. Borrowing that answer means this cache is
    /// exactly as strong as the mechanism already trusted with the source files, and introduces no new
    /// way to be wrong. Anything weaker (file dates, sizes, a count) would eventually show a user icons
    /// belonging to a different release, with nothing anywhere reporting a fault.
    /// </para>
    /// </summary>
    public static class RenderCachePolicy
    {
        /// <summary>
        /// True only when both versions are known AND identical. "I do not know" resolves to re-render:
        /// rendering again costs a second, while reusing wrongly costs a ribbon nobody can explain.
        /// </summary>
        public static bool CanReuse(string cachedVersion, string currentVersion)
        {
            if (string.IsNullOrWhiteSpace(cachedVersion)) return false;
            if (string.IsNullOrWhiteSpace(currentVersion)) return false;

            // Ordinal, case-SENSITIVE: the version is an opaque token its publisher controls, not a word.
            // Deciding that two spellings mean one thing would be a guess about someone else's format.
            return string.Equals(cachedVersion, currentVersion, System.StringComparison.Ordinal);
        }

        /// <summary>
        /// The directory name holding renders for one manifest version. Keying the FOLDER is what makes
        /// invalidation a whole-directory delete instead of a per-file sweep that can miss one.
        ///
        /// <para>
        /// The version arrives inside a DOWNLOADED manifest and is about to become a path segment, so it
        /// is untrusted input: anything that could traverse ("..") or break out (":", separators) is
        /// replaced. Never returns empty — an empty name would put bitmaps in the cache root and turn the
        /// version-scoped delete into a wipe of the whole cache directory.
        /// </para>
        /// </summary>
        /// <summary>
        /// Bumped whenever <see cref="IconIdentity.CacheKey"/> changes shape. The folder name is the only
        /// thing that invalidates a whole generation of renders — PrepareRenderCache deletes every folder
        /// that is not the current one — so without this bump the previous format's PNGs would sit in the
        /// cache directory forever: never read, because no key spells their name any more, and never
        /// deleted, because the manifest version did not change.
        /// </summary>
        private const string KeyFormat = "k2";

        public static string FolderNameFor(string version)
        {
            string fallback = "unversioned-" + KeyFormat;
            if (string.IsNullOrWhiteSpace(version)) return fallback;

            var safe = new System.Text.StringBuilder(version.Length);
            foreach (char c in version)
            {
                if (char.IsLetterOrDigit(c) || c == '-' || c == '_') safe.Append(c);
                else safe.Append('_');
            }

            string result = safe.ToString().Trim('_');
            return string.IsNullOrEmpty(result) ? fallback : result + "-" + KeyFormat;
        }
    }

    public static class IconPathGuard
    {
        /// <summary>
        /// Resolves <paramref name="fileName"/> (a manifest-supplied, relative icon path that MAY
        /// contain subfolders) against <paramref name="baseDir"/>, returning the absolute path ONLY
        /// when it stays strictly inside <paramref name="baseDir"/>. Rejects rooted/UNC names,
        /// traversal ("..") that escapes the base, and paths with invalid characters.
        /// </summary>
        /// <returns>true and sets <paramref name="fullPath"/> when safe; false otherwise.</returns>
        public static bool TryResolveWithin(string baseDir, string fileName, out string fullPath)
        {
            fullPath = null;

            if (string.IsNullOrWhiteSpace(baseDir) || string.IsNullOrWhiteSpace(fileName))
                return false;

            // A legitimate icon filename is always RELATIVE to the icons directory. An absolute or
            // UNC path ("C:\...", "\\server\share", "/etc/...") is never valid and is the classic
            // escape vector, so reject it before doing anything else.
            if (Path.IsPathRooted(fileName))
                return false;

            string baseFull;
            string combined;
            try
            {
                baseFull = Path.GetFullPath(baseDir);
                combined = Path.GetFullPath(Path.Combine(baseFull, fileName));
            }
            catch (Exception)
            {
                // ArgumentException/NotSupportedException/PathTooLongException from invalid chars or
                // an over-long path — treat as unsafe rather than throwing into the download loop.
                return false;
            }

            // Compare against the base dir WITH a trailing separator so a prefix match cannot slip
            // through to a sibling directory (e.g. "...\Icons" must not match "...\Icons_evil").
            char sep = Path.DirectorySeparatorChar;
            string baseWithSep = baseFull.EndsWith(sep.ToString(), StringComparison.Ordinal)
                ? baseFull
                : baseFull + sep;

            // Windows file system is case-insensitive; compare accordingly.
            if (!combined.StartsWith(baseWithSep, StringComparison.OrdinalIgnoreCase))
                return false;

            fullPath = combined;
            return true;
        }
    }

    // ════════════════════════════════════════════════════════════════════════════
    // Icon manifest models (icons_map.json).
    // ════════════════════════════════════════════════════════════════════════════

    /// <summary>The whole remote/local icon manifest.</summary>
    public sealed class IconConfig
    {
        [JsonProperty("Version")] public string Version { get; set; }
        [JsonProperty("Icons")] public List<IconMapItem> Icons { get; set; } = new List<IconMapItem>();
        [JsonProperty("ForceRefresh")] public bool ForceRefresh { get; set; }

        [JsonProperty("PreloadAssets")] public List<string> PreloadAssets { get; set; } = new List<string>();

        /// <summary>
        /// LOCAL-ONLY retry ledger — never present in the remote manifest. Assets that failed to
        /// download in the last partial sync (typically a HUMAN error: the file was never uploaded
        /// to the remote Icons/ folder, or its path in icons_map.json is misspelled → permanent 404).
        /// Non-empty forces the next sync past the "versions match" fast-path so ONLY the missing
        /// files are retried (everything already on disk is skipped by the File.Exists check) until
        /// the developer fixes the manifest. Omitted from JSON when null so a pristine remote copy
        /// stays pristine.
        /// </summary>
        [JsonProperty("PendingRetryFiles", NullValueHandling = NullValueHandling.Ignore)]
        public List<string> PendingRetryFiles { get; set; }
    }

    /// <summary>A single manifest entry: a control binding and/or a downloadable asset.</summary>
    public sealed class IconMapItem
    {
        [JsonProperty("ControlName")] public string ControlName { get; set; }
        [JsonProperty("FileName")] public string FileName { get; set; }
        [JsonProperty("ForceRefresh")] public bool ForceRefresh { get; set; }
        [JsonProperty("StateIcons")] public Dictionary<string, string> StateIcons { get; set; }
    }

    // ════════════════════════════════════════════════════════════════════════════
    // IconSyncPlanner — Decision 10-A: pure, testable extraction of the download-set building logic
    // that used to be inlined in IconService.SyncIconsInBackgroundAsync.
    //
    // Given a manifest, produces the ORDERED, de-duplicated list of assets to download:
    //   1. each control's default FileName,
    //   2. every StateIcons variant (Online/Offline/Premium/…),
    //   3. any extra PreloadAssets,
    // de-duplicated by file name (case-insensitive) — first occurrence wins, order preserved.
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
        /// <summary>
        /// The warning for a ForceRefresh left switched on, or null when none is.
        ///
        /// <para>
        /// ForceRefresh is a VERB stored in a STATE file. It is written to mean "fetch this one again
        /// now", but nothing clears it: the flag sits in the published manifest and re-downloads that
        /// file on EVERY sync, for every user, forever — until somebody remembers. Set globally it does
        /// that to all 63. There was no signal of any kind; the only trace is a per-file Debug line
        /// reading "Reason: GlobalForce", in a build whose file sink drops everything below Error.
        /// </para>
        /// <para>
        /// So this does not change the behaviour, it just stops the flag being silent. The message is
        /// composed here, away from the sync, because a warning nobody can unit-test is the same class
        /// of thing as a flag nobody can see.
        /// </para>
        /// </summary>
        public static string DescribeStandingForceRefresh(IconConfig config)
        {
            if (config == null) return null;

            if (config.ForceRefresh)
                return "ForceRefresh is ON for the WHOLE manifest, so every icon is re-downloaded on " +
                       "every sync by every user — not once, but until the flag is cleared. Set " +
                       "\"ForceRefresh\": false at the root of icons_map.json once the change has shipped.";

            var forced = new List<string>();
            if (config.Icons != null)
                foreach (var item in config.Icons)
                    if (item != null && item.ForceRefresh && !string.IsNullOrEmpty(item.ControlName))
                        forced.Add(item.ControlName);

            if (forced.Count == 0) return null;

            // Capped: this string reaches a log line, and a manifest with every item forced would
            // otherwise print all of them.
            const int shown = 10;
            string names = string.Join(", ", forced.GetRange(0, Math.Min(shown, forced.Count)));
            if (forced.Count > shown) names += $", +{forced.Count - shown} more";

            return $"ForceRefresh is ON for {forced.Count} manifest entr{(forced.Count == 1 ? "y" : "ies")} " +
                   $"({names}), so those files are re-downloaded on every sync by every user until the " +
                   "flag is cleared. Set \"ForceRefresh\": false on those entries in icons_map.json " +
                   "once the change has shipped.";
        }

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
                    if (string.IsNullOrEmpty(assetFile)) continue;

                    // A trailing slash means the author wrote a FOLDER. raw.githubusercontent.com has no
                    // directory listing, so a client cannot expand it — fetching "Copy/" as a file just
                    // 404s, and the failure is recorded as a permanent retry that never clears. Folders
                    // are expanded into their files when the manifest is authored (tools expand them and
                    // PreloadAssetsAreExpandedTests enforces it); skipping here is the safety net for a
                    // manifest that slipped through unexpanded.
                    if (assetFile.EndsWith("/", StringComparison.Ordinal) ||
                        assetFile.EndsWith("\\", StringComparison.Ordinal))
                        continue;

                    if (seen.Add(assetFile))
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
