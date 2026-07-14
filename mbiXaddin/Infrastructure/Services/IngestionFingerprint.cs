/* ========================================================================================================
 * FILE: IngestionFingerprint.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * The pure "decision fingerprint" builders extracted from DataIngestionService (god-class decomposition).
 * These turn a TableMetadataContext + DataSourceEntity into the hashes that decide whether a source's STORED
 * data would change — the heart of the "No Changes on VERSION_TAG change" fix (defect #5):
 *
 *   • BuildDecisionHashV1 — FROZEN legacy 32-bit hash, kept only to recognise a pre-v2 stored value during
 *                           the one-time v1→v2 migration (FingerprintMigrationPolicy).
 *   • BuildDecisionHashV2 — the canonical SHA-256 "v2:<hex>" over every data-determining input (delegates
 *                           the canonical serialization to the already-tested DecisionFingerprint).
 *   • BuildColumnFacets / BuildMapFacets — adapt the entity models into DecisionFingerprint facets.
 *
 * Static and deterministic (the only "side effect" is memoizing the context-stable part on the context),
 * so the adapters are unit-testable in isolation — see Core.Tests. The DB write (RestampDecisionHash) and
 * the _security-bound BuildSyncStateRecord stay in DataIngestionService: they are persistence, not hashing.
 * ======================================================================================================== */

using System.Collections.Generic;
using System.Text;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Models;
using mbiXaddin.Infrastructure.Database;

namespace mbiXaddin.Infrastructure.Services
{
    internal static class IngestionFingerprint
    {
        /// <summary>
        /// FROZEN legacy 32-bit fingerprint (v1) — DO NOT CHANGE. Kept ONLY to recognise a pre-v2 stored
        /// hash during the one-time v1→v2 migration (FingerprintMigrationPolicy): if this recompute still
        /// matches the stored value, the v1 inputs are unchanged and the caller restamps to v2 in place
        /// instead of re-downloading. Every NEW write is a v2 hash (<see cref="BuildDecisionHashV2"/>).
        /// </summary>
        internal static string BuildDecisionHashV1(TableMetadataContext context, DataSourceEntity source)
        {
            // Format: "VERSION_TAG|ACTIVE|REGION|MIN_LICENSE|SCHEMA_HASH"
            var sb = new StringBuilder(100);
            sb.Append(source.VERSION_TAG ?? "0").Append('|');
            sb.Append(source.IS_ACTIVE ? '1' : '0').Append('|');
            sb.Append((source.SOURCE_REGION ?? "").ToUpperInvariant().Trim()).Append('|');
            sb.Append(source.MIN_LICENSE_REQ).Append('|');
            sb.Append(SqlBuilderService.BuildSchemaHash(context));

            // Simple hash — not cryptographic, just for comparison
            int hash = 0;
            for (int i = 0; i < sb.Length; i++)
                hash = (hash * 31) + sb[i];

            return hash.ToString("X8");
        }

        /// <summary>
        /// The canonical SHA-256 data-decision fingerprint (v2, defect #5): "v2:&lt;64hex&gt;" over every
        /// input that determines this source's STORED data — the source fields, its resolved-profile
        /// mappings + transforms, and the entity's full column set + storage strategy. Unlike v1, a changed
        /// mapping / transform / column order / format / logic / semantic role is detected. The context-stable
        /// part is memoized on the context (identical for all the entity's sources).
        /// </summary>
        internal static string BuildDecisionHashV2(TableMetadataContext context, DataSourceEntity source)
        {
            string ctxHash = context.CachedDecisionColumnsHash
                ?? (context.CachedDecisionColumnsHash = DecisionFingerprint.ContextStableHash(
                        context.Definition.STORAGE_STRATEGY.ToString(),
                        BuildColumnFacets(context.Columns)));

            string profile = source.ResolveProfileKey();
            var maps = context.Maps.TryGetValue(profile, out var profileMaps)
                ? BuildMapFacets(profileMaps)
                : null;

            return DecisionFingerprint.Build(
                source.VERSION_TAG,
                source.IS_ACTIVE,
                source.SOURCE_REGION,
                source.MIN_LICENSE_REQ.ToString(),
                profile,
                source.SOURCE_URI,
                source.CONTEXT_PROPS?.SkipRows ?? 0,
                ctxHash,
                maps);
        }

        internal static List<DecisionFingerprint.ColumnFacet> BuildColumnFacets(
            IReadOnlyList<SchemaRuleEntity> columns)
        {
            var list = new List<DecisionFingerprint.ColumnFacet>(columns.Count);
            foreach (var c in columns)
                list.Add(new DecisionFingerprint.ColumnFacet
                {
                    AttributeKey = c.ATTRIBUTE_KEY,
                    DataType = c.DATA_TYPE.ToString(),
                    OrdinalPos = c.ORDINAL_POS,
                    IsPk = c.IS_PK,
                    IsMandatory = c.IS_MANDATORY,
                    IsVisible = c.IS_VISIBLE,
                    IsVirtual = c.IS_VIRTUAL,
                    LicenseTier = c.LICENSE_TIER.ToString(),
                    SemanticRole = c.SEMANTIC_ROLE.ToString(),
                    DisplayHeader = c.DISPLAY_HEADER,
                    UxConfigRaw = c.UX_CONFIG_RAW,
                    LogicConfigRaw = c.LOGIC_CONFIG_RAW
                });
            return list;
        }

        internal static List<DecisionFingerprint.MapFacet> BuildMapFacets(
            IReadOnlyList<DataMapEntity> maps)
        {
            var list = new List<DecisionFingerprint.MapFacet>(maps.Count);
            foreach (var m in maps)
                list.Add(new DecisionFingerprint.MapFacet
                {
                    TargetAttributeKey = m.TARGET_ATTRIBUTE_KEY,
                    SourceType = m.SOURCE_TYPE.ToString(),
                    MatchMode = m.MATCH_MODE.ToString(),
                    SourceExpression = m.SOURCE_EXPRESSION,
                    TransformChain = m.TRANSFORM_CHAIN
                });
            return list;
        }
    }
}
