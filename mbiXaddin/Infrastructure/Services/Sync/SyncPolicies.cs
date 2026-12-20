/* ========================================================================================================
 * FILE: SyncPolicies.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * Aggregates the pure, dependency-free sync-decision policies consolidated into one file:
 *   ReconciliationGate, OfflineEntitlementPolicy (+ OfflineEntitlementVerdict), IngestionSkipPolicy,
 *   and MetadataFreshnessPolicy (+ MetadataOrigin).
 *
 * The primary type — ReconciliationGate — is the single safety policy for SyncManager.Reconcile: it decides
 * which DESTRUCTIVE reconciliation steps are allowed to run, based on how trustworthy THIS run's
 * source-of-truth is.
 *
 * INVARIANT (the golden rule):
 *   Never destroy data on the user's device unless the state that drives the deletion was POSITIVELY
 *   (re)verified online during THIS session. A failure-to-verify (offline, server error, bad signature,
 *   clock skew, request timeout) must be treated as "unknown" — never as a "downgrade" or an "orphan".
 *
 * WHY A DEDICATED TYPE:
 *   This is the most dangerous logic in the product: a wrong "true" silently wipes paid-for cached data
 *   with no offline recovery. Centralising the policy in one dependency-free value type makes it
 *     (a) DRY      — one place instead of scattered if-conditions that can drift apart,
 *     (b) explicit — self-describing property names instead of opaque boolean math, and
 *     (c) testable — exercised in isolation without a database or the Office host.
 *
 * INPUTS:
 *   licenseVerified — the license tier was confirmed by a valid, signed server response this session
 *                     (AddinState.LicenseCheck.Status == Succeeded). "Free because we could not verify"
 *                     is NOT verified.
 *   metadataFresh   — the metadata Registry was rebuilt from a live server fetch this run (NOT loaded as
 *                     a stale SQLite fallback). A stale Registry must never drive orphan deletion.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Linq;

namespace mbiXaddin.Infrastructure.Services
{
    /// <summary>
    /// Immutable decision policy that gates the destructive operations inside SyncManager.Reconcile.
    /// Pure and dependency-free by design so the safety invariant can be unit-tested exhaustively.
    /// </summary>
    // 'readonly struct': the type is already immutable (get-only members only), so the modifier makes
    // that intent compiler-enforced and lets the JIT skip defensive copies when it is passed around.
    public readonly struct ReconciliationGate
    {
        /// <summary>License tier was positively verified online this session (signed server response).</summary>
        public bool LicenseVerified { get; }

        /// <summary>Metadata Registry was rebuilt from a live server fetch this run (not a SQLite fallback).</summary>
        public bool MetadataFresh { get; }

        public ReconciliationGate(bool licenseVerified, bool metadataFresh)
        {
            LicenseVerified = licenseVerified;
            MetadataFresh = metadataFresh;
        }

        /// <summary>
        /// License-tier enforcement drops every table above the current tier. It must only run on a
        /// verified tier — otherwise the Free safe-default (set when verification could not run) reads
        /// as a downgrade and wipes the cached paid data.
        /// </summary>
        public bool AllowLicenseEnforcement => LicenseVerified;

        /// <summary>
        /// Region enforcement truncates region-mismatched tables. The region comes from the verified user
        /// profile, so it shares the license-verified precondition.
        /// </summary>
        public bool AllowRegionEnforcement => LicenseVerified;

        /// <summary>
        /// Orphan cleanup drops tables/states that are absent from the Registry. It is only safe when the
        /// Registry is authoritative — i.e. freshly fetched from the server, not a stale offline snapshot.
        /// </summary>
        public bool AllowOrphanCleanup => MetadataFresh;

        /// <summary>
        /// Advancing the stored license/region watermark must only happen on a verified tier; otherwise an
        /// unverified Free-default would overwrite the true baseline and corrupt the next comparison.
        /// </summary>
        public bool AllowContextWatermarkSave => LicenseVerified;

        /// <summary>True only when every destructive reconciliation step is permitted (fully-trusted run).</summary>
        public bool AllowsAllDestructive
            => AllowLicenseEnforcement && AllowRegionEnforcement && AllowOrphanCleanup;

        public override string ToString()
            => "ReconciliationGate[licenseVerified=" + LicenseVerified + ", metadataFresh=" + MetadataFresh + "]";
    }

    // ============================================================
    // OFFLINE ENTITLEMENT POLICY (Signed Entitlement Kernel — D1/D2)
    // ============================================================

    /// <summary>Why an offline entitlement restore was granted or refused.</summary>
    public enum OfflineEntitlementVerdict
    {
        Grant = 0,
        SignatureInvalid = 1,   // RSA verify failed (covers tampering AND cross-machine copy — HWID is in the payload)
        ClockRollback = 2,      // proof signed in the "future" relative to this machine's clock
        StaleReplay = 3,        // proof older than the newest server timestamp ever verified on this machine
        LicenseInactive = 4,    // the SIGNED response says the license is not Active (expired/suspended/none)
        LicenseExpired = 5,     // the signed expiry date has passed since the proof was issued
        GraceExpired = 6        // proof is authentic but older than the offline grace window
    }

    /// <summary>
    /// Pure verdict for "may this session READ at the last-signed tier while the license
    /// cannot be re-verified online?". Primitives only, clocks injected — exhaustively unit-testable.
    ///
    /// Trust model (documented, accepted residual): the RSA signature is the real seal; a user who
    /// permanently blocks the license endpoint AND freezes the system clock keeps a tier they had
    /// legitimately paid for, bounded by the signed expiry date evaluated on that same clock. The
    /// SQLite cache is plaintext on disk anyway, so this window protects fresh downloads and UX —
    /// not data at rest. A Grant NEVER satisfies ReconciliationGate (read-only trust, no purge).
    /// </summary>
    public static class OfflineEntitlementPolicy
    {
        /// <summary>D2 (signed): grace window counted from the SIGNED server timestamp inside the proof.</summary>
        public const int GraceDays = 7;

        /// <summary>Tolerated forward clock skew before a future-dated proof reads as a rollback.</summary>
        public const int FutureSkewToleranceMinutes = 5;

        public static OfflineEntitlementVerdict Evaluate(
            bool signatureValid,
            bool licenseStatusActive,
            bool hasExpiry,
            System.DateTime expiryUtc,
            System.DateTime signedAtUtc,
            System.DateTime nowUtc,
            System.DateTime? watermarkUtc,
            int graceDays = GraceDays)
        {
            // 1. Authenticity first — nothing else is meaningful on a forged/copied proof.
            if (!signatureValid) return OfflineEntitlementVerdict.SignatureInvalid;

            // 2. A proof "from the future" means the local clock was rolled back past its issue time.
            if (signedAtUtc > nowUtc.AddMinutes(FutureSkewToleranceMinutes))
                return OfflineEntitlementVerdict.ClockRollback;

            // 3. Anti-replay (D4): never accept a proof older than the newest one ever verified here —
            //    a verified downgrade/expiry overwrites the proof AND advances the watermark, so the
            //    old premium proof is dead even if the file is restored from a backup.
            if (watermarkUtc.HasValue && signedAtUtc < watermarkUtc.Value)
                return OfflineEntitlementVerdict.StaleReplay;

            // 4. The signed truth itself must grant access: an Expired/Suspended verified response
            //    must never be revived by going offline (D5).
            if (!licenseStatusActive) return OfflineEntitlementVerdict.LicenseInactive;

            // 5. The signed expiry keeps counting while offline (date-only, mirrors UserProfile.IsActiveAt).
            //    No expiry recorded in the signed payload = lifetime license.
            if (hasExpiry && nowUtc.Date > expiryUtc.Date)
                return OfflineEntitlementVerdict.LicenseExpired;

            // 6. Grace window, anchored to the SIGNED timestamp — blocking the network cannot renew it.
            if (nowUtc > signedAtUtc.AddDays(graceDays))
                return OfflineEntitlementVerdict.GraceExpired;

            return OfflineEntitlementVerdict.Grant;
        }
    }

    // ============================================================
    // INGESTION SKIP POLICY (defect-② root fix — tier-aware unchanged)
    // ============================================================

    /// <summary>
    /// Pure decision for "must this source re-ingest because the tier it was INGESTED FOR differs
    /// from the tier that would be used NOW?" — evaluated BEFORE the SyncFreq and DecisionHash
    /// skips, so a stale-tier source can never hide behind "Not due" or "Unchanged".
    ///
    /// Asymmetric by design (mirrors the ReconciliationGate golden rule):
    ///   • upgrade   → ALWAYS resync (re-downloading MORE-entitled data over masked cells is not
    ///                 destructive, and grace-tier reads are RSA-backed);
    ///   • downgrade → only when the license was positively VERIFIED this session (an unverified
    ///                 Free session must never overwrite premium rows with masked ones);
    ///   • legacy/unparseable stored tier → treated as Free (weight 0) so old poisoned caches heal.
    /// Tier weights are ints ((int)LicenseTier) to keep this file dependency-free for net8 tests.
    /// </summary>
    public static class IngestionSkipPolicy
    {
        public static bool ShouldForceResync(int? storedTierWeight, int effectiveTierWeight, bool licenseVerified)
        {
            int stored = storedTierWeight ?? 0;                          // NULL/legacy → Free
            if (effectiveTierWeight > stored) return true;               // upgrade heals unconditionally
            if (effectiveTierWeight < stored) return licenseVerified;    // downgrade rewrites only on verified truth
            return false;                                                // same tier → hash/freq decide
        }
    }

    // ============================================================
    // INGESTION TRUST POLICY — may this run write data at all?
    // ============================================================

    /// <summary>
    /// Pure decision for "is the licence tier KNOWN well enough to ingest?".
    ///
    /// WHY INGESTION NEEDS ITS OWN GATE. The tier decides WHICH tables are pulled
    /// (<c>_registry.GetVisible(tierNow)</c>) and is stamped onto every row that lands. When nobody has
    /// answered for this device, the security kernel falls back to the Free safe default — correct for
    /// READ access, but ingesting on it writes the wrong subset and stamps it as if it were the truth.
    /// So the safe default that protects reads is exactly the wrong basis for a write.
    ///
    /// THE LINE IS DRAWN ON TRUST, NOT ON TIER. Three states, and only the first is unknown:
    ///   • Unverified  — nobody answered: no signed live verdict this session AND no valid signed
    ///                   offline proof (first-ever boot, or the grace window lapsed). BLOCK.
    ///   • CachedGrace — an RSA-signed proof named the user's REAL tier; only the network failed. ALLOW.
    ///   • Verified    — a signed live answer landed this session. ALLOW.
    ///
    /// A VERIFIED FREE USER IS NEVER BLOCKED, and neither is a verified-expired one: both carry tier
    /// Free with IsActive=false, which makes them indistinguishable from the unknown default on the
    /// tier and IsActive axes. Only the verification axis separates them — which is why this predicate
    /// reads that axis and nothing else. A "simplification" to <c>IsUserActive</c> or
    /// <c>GetCurrentTier() == Free</c> silently blocks paying-but-expired and legitimately-free users.
    ///
    /// Weights are ints ((int)TierVerification) to keep this file dependency-free for the net8 tests —
    /// the same idiom <see cref="IngestionSkipPolicy"/> uses. The enum-to-int binding is not enforced by
    /// the compiler, so it is pinned by IngestionTrustContractTests in Core.Tests, the one project that
    /// links both this file and SecurityContext.cs. That test is not optional: reordering the enum
    /// without it would silently invert the rule.
    /// </summary>
    public static class IngestionTrustPolicy
    {
        /// <summary>
        /// (int)TierVerification.CachedGrace — the lowest trust level that still names the user's REAL
        /// tier, and therefore the lowest one that may be written to disk.
        /// </summary>
        public const int MinTrustedVerificationWeight = 1;

        /// <summary>True when the tier is genuinely unknown and NEW ingestion must be withheld.</summary>
        public static bool ShouldWithholdIngestion(int verificationWeight)
            => verificationWeight < MinTrustedVerificationWeight;

        /// <summary>Exact inverse of <see cref="ShouldWithholdIngestion"/>, for readable call sites.</summary>
        public static bool AllowsIngestion(int verificationWeight)
            => !ShouldWithholdIngestion(verificationWeight);
    }

    // ============================================================
    // METADATA FRESHNESS / ORIGIN POLICY (defect #1 — cache-vs-live provenance)
    // ============================================================

    /// <summary>
    /// Where the metadata Registry that drives THIS run actually came from. The distinction is a
    /// data-safety gate, not a cosmetic one: destructive orphan cleanup (SyncManager.CleanOrphanTables)
    /// may only run on a <see cref="Live"/> registry — a <see cref="Cache"/> registry (served from the
    /// 24h SQLite TTL without touching the network) is NOT authoritative enough to delete tables.
    /// </summary>
    public enum MetadataOrigin
    {
        /// <summary>Registry was rebuilt from a live server fetch this run (authoritative for deletion).</summary>
        Live = 0,

        /// <summary>Registry was served from the 24h SQLite TTL cache — no live fetch this run.</summary>
        Cache = 1
    }

    /// <summary>
    /// Pure decision for "did the metadata come from a live fetch or the TTL cache this run?" — the
    /// fact that ultimately feeds ReconciliationGate.MetadataFresh. Kept dependency-free (primitives
    /// only) so the cache-vs-live provenance rule is exhaustively unit-testable without a database or
    /// the Office host, mirroring <see cref="IngestionSkipPolicy"/> and <see cref="ReconciliationGate"/>.
    ///
    /// The cache may be SERVED (Origin=Cache) only when EVERY one of these holds:
    ///   • no forced refresh was requested,
    ///   • the TTL marker is still fresh (&lt; 24h),
    ///   • the SQLite load actually succeeded, and
    ///   • it produced at least one usable source (an all-empty load must heal via a live fetch).
    /// Any other combination goes to the live pipeline (Origin=Live).
    /// </summary>
    public static class MetadataFreshnessPolicy
    {
        public static MetadataOrigin DetermineOrigin(
            bool forceRefresh, bool cacheFresh, bool cacheLoaded, bool cacheHasUsableSources)
        {
            if (!forceRefresh && cacheFresh && cacheLoaded && cacheHasUsableSources)
                return MetadataOrigin.Cache;

            return MetadataOrigin.Live;
        }
    }
    /// <summary>
    /// The config keys a live fetch left out for a Critical finding (ConfigRowRule, #729) or as a repeated
    /// SOURCE_KEY (ConfigKeyRepeats, #967). Those rows are not
    /// in the registry, but orphan cleanup must not treat them as removed: the owner's answer on #729
    /// (2026-12-18, «Keep the data»), a typo in the sheet hides the row and keeps its downloaded data
    /// until the sheet is fixed. Pure and dependency-free, like the policies above.
    /// </summary>
    public sealed class LeftOutConfigKeys
    {
        private readonly Dictionary<string, string> _entities = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _sources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _sourceEntities = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Nothing left out (an offline load, a cache hit, or a clean sheet).</summary>
        public static readonly LeftOutConfigKeys None = new LeftOutConfigKeys(null, null);

        /// <param name="definitions">(ENTITY_KEY, DISPLAY_NAME) of each left-out SYS_DEFINITIONS row. Blank keys
        /// are ignored: such a row never had a table.</param>
        /// <param name="sources">(TARGET_ENTITY_KEY, SOURCE_KEY) of each left-out SYS_DATA_SOURCES row. A blank
        /// target is ignored (the row was never linked to a table); a blank source key is kept as one.</param>
        public LeftOutConfigKeys(IEnumerable<(string Key, string DisplayName)> definitions,
            IEnumerable<(string Entity, string Source)> sources)
        {
            foreach (var (key, display) in definitions ?? Enumerable.Empty<(string, string)>())
                if (!string.IsNullOrWhiteSpace(key)) _entities[key.Trim()] = display;
            foreach (var (entity, source) in sources ?? Enumerable.Empty<(string, string)>())
            {
                if (string.IsNullOrWhiteSpace(entity)) continue;
                _sources.Add(Pair(entity, source));
                _sourceEntities.Add(entity.Trim());
            }
        }

        public bool IsEmpty => _entities.Count == 0 && _sources.Count == 0;

        /// <summary>The left-out definitions: their table name and display name (for library files).</summary>
        public IEnumerable<KeyValuePair<string, string>> Definitions => _entities;

        /// <summary>true when <paramref name="table"/> belongs to a definition left out this sync.</summary>
        public bool KeepsTable(string table) => table != null && _entities.ContainsKey(table);

        /// <summary>
        /// true when a sync state (and the rows it wrote) belongs to a left-out definition or source.
        /// </summary>
        public bool KeepsState(string entityKey, string sourceKey) =>
            entityKey != null && (_entities.ContainsKey(entityKey) || _sources.Contains(Pair(entityKey, sourceKey)));

        /// <summary>
        /// true when some source of <paramref name="entityKey"/> was left out: a table left with no source for
        /// that reason keeps its rows instead of being emptied as "a table with no sources".
        /// </summary>
        public bool HasSourcesLeftOutFor(string entityKey) => entityKey != null && _sourceEntities.Contains(entityKey);

        private static string Pair(string entity, string source) => entity.Trim() + "|" + (source ?? string.Empty).Trim();

        // ── Kept beside the metadata cache (#749 gate r3): a cache boot or a restart within the 24h TTL must
        //    know what the last live fetch left out, or ingestion empties the table and a downgrade misses it.
        //    One record per line: "D<TAB>key<TAB>display" or "S<TAB>entity<TAB>source".

        /// <summary>The keys as text, for the sync-state record beside the metadata cache.</summary>
        public string Serialize()
        {
            var lines = new List<string>();
            foreach (var d in _entities) lines.Add("D\t" + Clean(d.Key) + "\t" + Clean(d.Value));
            foreach (var pair in _sources)
            {
                int bar = pair.IndexOf('|');
                lines.Add("S\t" + Clean(pair.Substring(0, bar)) + "\t" + Clean(pair.Substring(bar + 1)));
            }
            return string.Join("\n", lines);
        }

        /// <summary>Reads <see cref="Serialize"/>'s text. Null, empty or unreadable lines give nothing.</summary>
        public static LeftOutConfigKeys Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return None;
            var defs = new List<(string, string)>();
            var sources = new List<(string, string)>();
            foreach (var line in text.Split('\n'))
            {
                var f = line.TrimEnd('\r').Split('\t');
                if (f.Length != 3) continue;
                if (f[0] == "D") defs.Add((f[1], f[2]));
                else if (f[0] == "S") sources.Add((f[1], f[2]));
            }
            return defs.Count == 0 && sources.Count == 0 ? None : new LeftOutConfigKeys(defs, sources);
        }

        private static string Clean(string value) =>
            (value ?? string.Empty).Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');
    }
}
