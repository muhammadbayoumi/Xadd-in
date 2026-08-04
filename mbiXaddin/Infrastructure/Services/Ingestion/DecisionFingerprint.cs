/* ========================================================================================================
 * FILE: DecisionFingerprint.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * Canonical, collision-resistant DATA-decision fingerprint (v2) — defect #5. Replaces the old 32-bit
 * polynomial over a handful of fields (VERSION_TAG|IS_ACTIVE|REGION|MIN_LICENSE|SCHEMA_HASH) that silently
 * missed mapping / transform / column-order / format / logic changes.
 *
 * Every input that determines a source's STORED data is LENGTH-PREFIXED (so "A"+"B" can never collide with
 * "AB"+"") and hashed with SHA-256, tagged "v2:<64hex>". Dependency-free (primitives + facet DTOs) so the
 * canonicalization is exhaustively unit-testable, mirroring IngestionSkipPolicy / MetadataFreshnessPolicy.
 *
 * SCOPE = the 4 DATA-affecting system tables: SYS_DEFINITIONS (STORAGE_STRATEGY), SYS_SCHEMA_RULES (the full
 * column set), SYS_DATA_SOURCES (the source fields), SYS_DATA_MAP (mappings + transforms). SYS_EXPORT_VIEWS
 * and SYS_RIBBON_CONTROLS are display/UI concerns applied by the forced live metadata reload, so they are
 * deliberately NOT part of a data re-download decision — including them would re-download data on a pure
 * ribbon/view edit (and SYS_RIBBON_CONTROLS is global → any button edit would re-download everything).
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using mbiXaddin.Core;

namespace mbiXaddin.Infrastructure.Services
{
    /// <summary>
    /// Builds the v2 data-decision fingerprint. Pure and dependency-free (only <see cref="HashUtility"/>).
    /// </summary>
    public static class DecisionFingerprint
    {
        /// <summary>Prefix stamped on every v2 digest, used to tell a v2 hash from a legacy v1 one.</summary>
        public const string V2Prefix = "v2:";

        /// <summary>
        /// One column's full definition (SYS_SCHEMA_RULES) — everything that affects the stored data OR
        /// how it is stored/displayed: type, order, flags, tier, semantic role, header, and the raw
        /// UX/LOGIC config bags. (FK_REF is intentionally absent — it is not yet a real column.)
        /// </summary>
        public sealed class ColumnFacet
        {
            public string AttributeKey;
            public string DataType;
            public int OrdinalPos;
            public bool IsPk;
            public bool IsMandatory;
            public bool IsVisible;
            public bool IsVirtual;
            public string LicenseTier;
            public string SemanticRole;
            public string DisplayHeader;
            public string UxConfigRaw;
            public string LogicConfigRaw;
        }

        /// <summary>One mapping row (SYS_DATA_MAP) including its transform chain.</summary>
        public sealed class MapFacet
        {
            public string TargetAttributeKey;
            public string SourceType;
            public string MatchMode;
            public string SourceExpression;
            public string TransformChain;
        }

        /// <summary>
        /// The context-stable portion of the fingerprint: storage strategy + the full column set.
        /// Identical for every source of one entity, so the caller memoizes it on the (immutable)
        /// context. Returns a raw hex digest (NO "v2:" prefix — it is an internal building block).
        /// </summary>
        public static string ContextStableHash(string storageStrategy, IEnumerable<ColumnFacet> columns)
        {
            var sb = new StringBuilder(256);
            AppendField(sb, "STRAT", storageStrategy);

            // Deterministic order: sort by AttributeKey. A pure reorder is still detected because each
            // column's OrdinalPos is a HASHED field — so the hash never depends on enumeration order,
            // yet a reorder (which changes OrdinalPos values) flips it.
            var sorted = new List<ColumnFacet>(columns ?? Array.Empty<ColumnFacet>());
            sorted.Sort((a, b) => string.CompareOrdinal(a?.AttributeKey, b?.AttributeKey));

            AppendCount(sb, "COLS", sorted.Count);
            foreach (var c in sorted)
            {
                AppendField(sb, "K", c?.AttributeKey);
                AppendField(sb, "T", c?.DataType);
                AppendField(sb, "O", c == null ? null : c.OrdinalPos.ToString(CultureInfo.InvariantCulture));
                AppendField(sb, "FL", c == null ? null : Flags(c));
                AppendField(sb, "LIC", c?.LicenseTier);
                AppendField(sb, "ROLE", c?.SemanticRole);
                AppendField(sb, "HDR", c?.DisplayHeader);
                AppendField(sb, "UX", c?.UxConfigRaw);
                AppendField(sb, "LG", c?.LogicConfigRaw);
            }
            return HashUtility.Sha256Hex(sb.ToString());
        }

        /// <summary>
        /// The full per-source fingerprint. <paramref name="contextStableHash"/> comes from
        /// <see cref="ContextStableHash"/> (memoized on the context). Returns "v2:&lt;64hex&gt;".
        /// A null <paramref name="versionTag"/> stays distinct from "" and from "0".
        /// </summary>
        public static string Build(
            string versionTag, bool isActive, string sourceRegion, string minLicense,
            string profileKey, string sourceUri, int skipRows,
            string contextStableHash, IEnumerable<MapFacet> maps)
        {
            var sb = new StringBuilder(256);
            AppendField(sb, "VER", versionTag);
            AppendField(sb, "ACT", isActive ? "1" : "0");
            AppendField(sb, "REG", (sourceRegion ?? string.Empty).ToUpperInvariant().Trim());
            AppendField(sb, "LICREQ", minLicense);
            AppendField(sb, "PRF", profileKey);
            AppendField(sb, "URI", sourceUri);
            // The "/h" suffix records WHICH READING of skipRows produced the stored rows: since the header
            // fix, N counts metadata lines ABOVE the header; before it, the same N dropped rows BELOW the
            // header. Without the tag the number hashes identically under both readings, so a source already
            // synced under the old meaning reports "unchanged" forever and keeps mis-parsed rows. Tagging
            // ONLY when skipRows > 0 is deliberate: at 0 the two readings coincide, so every skipRows=0
            // source keeps a byte-identical hash and nothing re-downloads except the sources that changed
            // meaning. This is why V2Prefix is NOT bumped — a blanket bump would re-ingest all 16 sources.
            AppendField(sb, "SKIP", skipRows > 0
                ? skipRows.ToString(CultureInfo.InvariantCulture) + "/h"
                : skipRows.ToString(CultureInfo.InvariantCulture));
            AppendField(sb, "CTX", contextStableHash);

            // Deterministic order — mapping rows are order-independent inputs.
            var sorted = new List<MapFacet>(maps ?? Array.Empty<MapFacet>());
            sorted.Sort(CompareMaps);

            AppendCount(sb, "MAPS", sorted.Count);
            foreach (var m in sorted)
            {
                AppendField(sb, "MT", m?.TargetAttributeKey);
                AppendField(sb, "MS", m?.SourceType);
                AppendField(sb, "MM", m?.MatchMode);
                AppendField(sb, "ME", m?.SourceExpression);
                AppendField(sb, "MX", m?.TransformChain);
            }
            return V2Prefix + HashUtility.Sha256Hex(sb.ToString());
        }

        private static string Flags(ColumnFacet c) =>
            (c.IsPk ? "P" : "") + (c.IsMandatory ? "M" : "") +
            (c.IsVisible ? "V" : "") + (c.IsVirtual ? "I" : "");

        private static int CompareMaps(MapFacet a, MapFacet b)
        {
            int r = string.CompareOrdinal(a?.TargetAttributeKey, b?.TargetAttributeKey);
            if (r != 0) return r;
            r = string.CompareOrdinal(a?.SourceExpression, b?.SourceExpression);
            if (r != 0) return r;
            return string.CompareOrdinal(a?.TransformChain, b?.TransformChain);
        }

        // Length-prefixed field: "<tag>=<len>:<value>;". A null value uses length -1, which is distinct
        // from an empty string (length 0) and from any literal content — so null/""/"0" never collide.
        private static void AppendField(StringBuilder sb, string tag, string value)
        {
            sb.Append(tag).Append('=');
            if (value == null) { sb.Append("-1:;"); return; }
            sb.Append(value.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(value).Append(';');
        }

        private static void AppendCount(StringBuilder sb, string tag, int count)
            => sb.Append(tag).Append('#').Append(count.ToString(CultureInfo.InvariantCulture)).Append(';');
    }

    // ============================================================
    // FINGERPRINT MIGRATION POLICY (defect #5 — v1 → v2, lazy self-heal)
    // ============================================================

    /// <summary>What to do with a source whose stored decision hash is being compared under v2.</summary>
    public enum FingerprintMigrationDecision
    {
        /// <summary>Inputs changed (or first sync) → re-download and re-ingest; the new hash is v2.</summary>
        Reingest = 0,

        /// <summary>Legacy v1 hash whose v1 inputs are unchanged → upgrade the stored hash to v2 in
        /// place, WITHOUT re-downloading (no data touch, no masking — safe for offline/expired users).</summary>
        SkipRestampToV2 = 1,

        /// <summary>Already-v2 hash that still matches → genuine "no changes", skip.</summary>
        SkipUnchanged = 2
    }

    /// <summary>
    /// Pure decision for the one-time v1→v2 fingerprint migration. Kept dependency-free so the whole
    /// v1/v2 × match/mismatch matrix is exhaustively unit-testable, mirroring the other sync policies.
    ///
    /// A naive algorithm swap would flip EVERY stored hash to "changed" and force a mass re-download —
    /// which, on an unverified/expired session, could mask paid rows, and on Office 32-bit risks the
    /// deferred OOM (#13). Instead: a legacy hash whose FROZEN v1 recompute still matches means the
    /// inputs did not change, so we only restamp the format (no re-ingest). Genuinely-changed sources
    /// re-ingest and write v2 as normal.
    /// </summary>
    public static class FingerprintMigrationPolicy
    {
        public static FingerprintMigrationDecision Decide(string storedHash, string v1Current, string v2Current)
        {
            if (string.IsNullOrEmpty(storedHash))
                return FingerprintMigrationDecision.Reingest;   // never synced → first ingest

            if (storedHash.StartsWith(DecisionFingerprint.V2Prefix, StringComparison.Ordinal))
                return storedHash == v2Current
                    ? FingerprintMigrationDecision.SkipUnchanged
                    : FingerprintMigrationDecision.Reingest;

            // Legacy 32-bit v1 hash.
            return storedHash == v1Current
                ? FingerprintMigrationDecision.SkipRestampToV2
                : FingerprintMigrationDecision.Reingest;
        }
    }
}
