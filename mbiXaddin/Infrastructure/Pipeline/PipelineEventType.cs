using System;
using System.Collections.Generic;

namespace mbiXaddin.Infrastructure.Pipeline
{
    /// <summary>
    /// Typed taxonomy of pipeline EVENT types (pipeline-observability roadmap P2) — the canonical
    /// replacement for the stringly-typed <c>PipelineEvent</c> constants stored in
    /// <c>_SYS_PIPELINE_LOG.EVENT_TYPE</c>.
    ///
    /// Introduced UNUSED (strangler): producers/consumers migrate in P2.2, then the string constants
    /// are deleted in P2.3. <see cref="PipelineEventTypes.ToToken"/> emits the EXACT legacy token, so
    /// the DB format and existing rows are unchanged by the migration.
    ///
    /// NOTE: persistent-ALERT types (PK_MISSING, MANDATORY_UNMAPPED, …) are a SEPARATE axis owned by
    /// <c>AlertCatalog</c> and are intentionally NOT included here.
    /// </summary>
    public enum PipelineEventType
    {
        Unknown = 0,

        // Sync lifecycle
        SyncStart, SyncEnd, SyncSkip,

        // Validation
        Validate, ValidateWarn, ValidateFail,

        // Schema
        SchemaDrift, SchemaCreate, SchemaDrop,

        // Column mapping
        MapResolve, MapFail, MapConstant, MapContext, MapFormula,

        // Data transforms
        Transform, TransformFail, TransformStep,

        // Data ingestion
        Ingest, RowDrop, RowSkip,

        // Default values
        DefaultUsed, NullStored,

        // Type conversion
        TypeConvert, TypeConvertFail,

        // Preset resolution
        PresetOk, PresetFail, PresetMissing,

        // General
        Warning, Error, Info,

        // Cross-reference integrity
        OrphanColumn, OrphanSource, NoMapping, DuplicateKey,

        // License / access
        AccessBlocked, AccessTeaser, RegionBlocked
    }

    /// <summary>
    /// String-token bridge for <see cref="PipelineEventType"/>. The tokens mirror the legacy
    /// <c>PipelineEvent</c> constants EXACTLY, so it round-trips with data already in
    /// <c>_SYS_PIPELINE_LOG</c>. Pure, culture-invariant, never throws.
    /// </summary>
    public static class PipelineEventTypes
    {
        // Single source of truth: enum -> the exact EVENT_TYPE token written to the DB.
        private static readonly Dictionary<PipelineEventType, string> _toToken =
            new Dictionary<PipelineEventType, string>
            {
                { PipelineEventType.SyncStart, "SYNC_START" },
                { PipelineEventType.SyncEnd, "SYNC_END" },
                { PipelineEventType.SyncSkip, "SYNC_SKIP" },
                { PipelineEventType.Validate, "VALIDATE" },
                { PipelineEventType.ValidateWarn, "VALIDATE_WARN" },
                { PipelineEventType.ValidateFail, "VALIDATE_FAIL" },
                { PipelineEventType.SchemaDrift, "SCHEMA_DRIFT" },
                { PipelineEventType.SchemaCreate, "SCHEMA_CREATE" },
                { PipelineEventType.SchemaDrop, "SCHEMA_DROP" },
                { PipelineEventType.MapResolve, "MAP_RESOLVE" },
                { PipelineEventType.MapFail, "MAP_FAIL" },
                { PipelineEventType.MapConstant, "MAP_CONSTANT" },
                { PipelineEventType.MapContext, "MAP_CONTEXT" },
                { PipelineEventType.MapFormula, "MAP_FORMULA" },
                { PipelineEventType.Transform, "TRANSFORM" },
                { PipelineEventType.TransformFail, "TRANSFORM_FAIL" },
                { PipelineEventType.TransformStep, "TRANSFORM_STEP" },
                { PipelineEventType.Ingest, "INGEST" },
                { PipelineEventType.RowDrop, "ROW_DROP" },
                { PipelineEventType.RowSkip, "ROW_SKIP" },
                { PipelineEventType.DefaultUsed, "DEFAULT_USED" },
                { PipelineEventType.NullStored, "NULL_STORED" },
                { PipelineEventType.TypeConvert, "TYPE_CONVERT" },
                { PipelineEventType.TypeConvertFail, "TYPE_CONVERT_FAIL" },
                { PipelineEventType.PresetOk, "PRESET_OK" },
                { PipelineEventType.PresetFail, "PRESET_FAIL" },
                { PipelineEventType.PresetMissing, "PRESET_MISSING" },
                { PipelineEventType.Warning, "WARNING" },
                { PipelineEventType.Error, "ERROR" },
                { PipelineEventType.Info, "INFO" },
                { PipelineEventType.OrphanColumn, "ORPHAN_COLUMN" },
                { PipelineEventType.OrphanSource, "ORPHAN_SOURCE" },
                { PipelineEventType.NoMapping, "NO_MAPPING" },
                { PipelineEventType.DuplicateKey, "DUPLICATE_KEY" },
                { PipelineEventType.AccessBlocked, "ACCESS_BLOCKED" },
                { PipelineEventType.AccessTeaser, "ACCESS_TEASER" },
                { PipelineEventType.RegionBlocked, "REGION_BLOCKED" },
            };

        private static readonly Dictionary<string, PipelineEventType> _fromToken = BuildReverse();

        private static Dictionary<string, PipelineEventType> BuildReverse()
        {
            var d = new Dictionary<string, PipelineEventType>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in _toToken) d[kv.Value] = kv.Key;
            return d;
        }

        /// <summary>The exact EVENT_TYPE token to store. <see cref="PipelineEventType.Unknown"/> (or any
        /// unmapped value) falls back to "INFO" — a valid, neutral token.</summary>
        public static string ToToken(PipelineEventType type) =>
            _toToken.TryGetValue(type, out var token) ? token : "INFO";

        /// <summary>Parses a stored EVENT_TYPE token (case- and whitespace-insensitive); unrecognised
        /// or empty input returns <see cref="PipelineEventType.Unknown"/>.</summary>
        public static PipelineEventType FromToken(string token)
        {
            if (string.IsNullOrWhiteSpace(token)) return PipelineEventType.Unknown;
            return _fromToken.TryGetValue(token.Trim(), out var t) ? t : PipelineEventType.Unknown;
        }

        /// <summary>True if the token maps to a known pipeline event type.</summary>
        public static bool IsKnown(string token) => FromToken(token) != PipelineEventType.Unknown;
    }
}
