/* ========================================================================================================
 * FILE: ConfigResolver.cs
 * NAMESPACE: mbiXaddin.Core.Configuration
 * --------------------------------------------------------------------------------------------------------
 * Resolves raw JSON bags (_RAW properties) into strongly-typed config objects.
 *
 * WHAT IT DOES:
 *   Takes a raw JSON string like: {"Width":200,"Format":"#,##0.00","Align":"Right"}
 *   Deserializes it into the target config type.
 *   Returns: ColumnUxConfig { Width=200, Format="#,##0.00", Align="Right" }
 *
 * SUPPORTED INPUTS:
 *   1. Direct JSON:   {"Width":120,"Format":"#,##0.00"}
 *   2. Null/empty:    null or "" → returns default config
 *
 * SUPPORTED TARGETS:
 *   TableDefinitionEntity → UX_CONFIG_RAW  → TableUxConfig
 *                         → SYS_CONFIG_RAW → TableSysConfig
 *   SchemaRuleEntity      → UX_CONFIG_RAW  → ColumnUxConfig
 *                         → LOGIC_CONFIG_RAW → ColumnLogicConfig
 *   DataSourceEntity      → CONTEXT_PROPS_RAW → SourceContextProps
 *   DataMapEntity         → PROCESS_CONFIG_RAW → MapProcessConfig
 *
* DESIGN:
 *   - Static class — no state, no DI needed
 *   - Never throws — returns default config on any error
 *   - ILoggerService passed as optional parameter — null = silent mode (backward compatible)
 *   - All silent failures logged: broken JSON, deserialize failure
 *   (The legacy {"$preset":"KEY"} reference mechanism was retired with SYS_CONFIG_PRESETS.)
 *   ======================================================================================================== */

using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Models;
using mbiXaddin.Core.Utils;
using mbiXaddin.Infrastructure.Logging;  // ILoggerService — passed as optional param
using mbiXaddin.Infrastructure.Pipeline;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;

namespace mbiXaddin.Core.Configuration
{
    public static class ConfigResolver
    {
        // ============================================================
        // SECTION 1: RESOLVE SINGLE RAW → CONFIG
        // ============================================================

        /// <summary>
        /// Resolves a raw JSON string into a strongly-typed config object.
        /// Handles: null, empty, and direct JSON.
        /// Never throws — returns default(T) on any error and logs the failure.
        /// </summary>
        /// <param name="logger">Optional — pass from MetadataOrchestrator for full traceability.</param>
        public static T Resolve<T>(
            string rawJson,
            string targetBag = null,
            ILoggerService logger = null,
            PipelineSession session = null) where T : class, new()
        {
            string typeName = typeof(T).Name;

            // ── Empty → default config (not an error — many fields are optional) ─────
            if (string.IsNullOrWhiteSpace(rawJson))
                return new T();

            try
            {
                string trimmed = rawJson.Trim();

                // ── Not JSON → log and return default ────────────────────────────────
                // A config bag must be a JSON object, e.g. {"Width":120}.
                if (!trimmed.StartsWith("{"))
                {
                    logger?.LogWarning(
                        $"[ConfigResolver] [ERR_FORMAT] Cannot resolve {typeName} " +
                        $"(bag='{targetBag ?? "any"}'): raw value does not start with '{{'. " +
                        $"Got: '{Truncate(trimmed, 60)}'. " +
                        $"A config bag must be a JSON object, e.g. {{\"Key\":\"Value\"}}. " +
                        $"Falling back to default {typeName}.",
                        "ConfigResolver");
                    session?.LogPresetFail(trimmed,
                        $"Raw value is not valid JSON (missing '{{' prefix). " +
                        $"Got: '{Truncate(trimmed, 60)}'. Target={typeName}, Bag={targetBag ?? "any"}.");
                    return new T();
                }
                JObject localObj;
                try
                {
                    localObj = JObject.Parse(trimmed);
                }
                catch (Exception parseEx)
                {
                    logger?.LogWarning(
                        $"[ConfigResolver] [ERR_FORMAT] Failed to parse JSON for {typeName} " +
                        $"(bag='{targetBag ?? "any"}'). " +
                        $"JSON content: '{Truncate(trimmed, 80)}'. " +
                        $"Parse error: {parseEx.Message}. " +
                        $"Falling back to default {typeName}.",
                        "ConfigResolver");
                    session?.LogPresetFail("JSON_PARSE",
                        $"Failed to parse JSON for {typeName}. " +
                        $"Content: '{Truncate(trimmed, 80)}'. Error: {parseEx.Message}.");
                    return new T();
                }
                // ── Direct JSON → typed config (the $preset mechanism was retired) ────
                var directResult = SafeDeserialize<T>(localObj, logger, "direct-json", targetBag);

                logger?.LogTrace(
                    $"[ConfigResolver] Direct JSON → {typeName} resolved. " +
                    $"Properties applied: {localObj.Count} (bag='{targetBag ?? "any"}')",
                    "ConfigResolver");

                return directResult;
            }
            catch (Exception ex)
            {
                logger?.LogError(
                    $"[ConfigResolver] Unexpected error resolving {typeName} " +
                    $"(bag='{targetBag ?? "any"}'). " +
                    $"Raw JSON: '{Truncate(rawJson, 80)}'. " +
                    $"Falling back to default {typeName}.",
                    ex,
                    "ConfigResolver");
                session?.LogPresetFail("UNEXPECTED",
                    $"Unexpected error resolving {typeName}: {ex.Message}.");
                return new T();
            }

        }
        // ============================================================
        // SECTION 2: BATCH RESOLVE — ALL ENTITIES IN A CONTEXT
        // ============================================================

        public static void ResolveDefinition(
                            TableDefinitionEntity def,
                            ILoggerService logger = null,
                            PipelineSession session = null)
        {
            if (def == null) return;

            def.UX_CONFIG = Resolve<TableUxConfig>(
                def.UX_CONFIG_RAW, "UX_CONFIG", logger, session);

            def.SYS_CONFIG = Resolve<TableSysConfig>(
                def.SYS_CONFIG_RAW, "SYS_CONFIG", logger, session);
        }
        public static void ResolveColumn(
                    SchemaRuleEntity col,
                    ILoggerService logger = null,
                    PipelineSession session = null)
        {
            if (col == null) return;

            col.UX_CONFIG = Resolve<ColumnUxConfig>(
                            col.UX_CONFIG_RAW, "UX_CONFIG", logger, session);

            col.LOGIC_CONFIG = Resolve<ColumnLogicConfig>(
                col.LOGIC_CONFIG_RAW, "LOGIC_CONFIG", logger, session);
        }

        public static void ResolveSource(
                    DataSourceEntity source,
                    ILoggerService logger = null,
                    PipelineSession session = null)
        {
            if (source == null) return;

            source.CONTEXT_PROPS = Resolve<SourceContextProps>(
                            source.CONTEXT_PROPS_RAW, "CONTEXT_PROPS", logger, session);
        }

        public static void ResolveMap(
                    DataMapEntity map,
                    ILoggerService logger = null,
                    PipelineSession session = null)
        {
            if (map == null) return;

            map.PROCESS_CONFIG = Resolve<MapProcessConfig>(
                            map.PROCESS_CONFIG_RAW, "PROCESS_CONFIG", logger, session);
        }
        /// <summary>
        /// Resolves ALL _RAW bags for all entities in a context.
        /// Call this once after building the context graph (Phase 2.5 in MetadataOrchestrator).
        /// Logs a summary line on completion so the user can confirm all presets were applied.
        /// </summary>
        public static void ResolveAll(
                    TableDefinitionEntity definition,
                    IEnumerable<SchemaRuleEntity> columns,
                    IEnumerable<DataSourceEntity> sources,
                    IEnumerable<DataMapEntity> maps,
                    ILoggerService logger = null,
                    PipelineSession session = null)
        {
            string entityKey = definition?.ENTITY_KEY ?? "UNKNOWN";

            var colList = columns?.ToList();
            var srcList = sources?.ToList();
            var mapList = maps?.ToList();

            // ── Resolve each entity type ──────────────────────────────────────────────
            ResolveDefinition(definition, logger, session);

            if (colList != null)
                foreach (var col in colList)
                    ResolveColumn(col, logger, session);

            if (srcList != null)
                foreach (var src in srcList)
                    ResolveSource(src, logger, session);

            if (mapList != null)
                foreach (var map in mapList)
                    ResolveMap(map, logger, session);
            // ── Summary ───────────────────────────────────────────────────────────────
            logger?.LogTrace(
                $"[ConfigResolver] ResolveAll complete for '{entityKey}' — " +
                $"Columns={colList?.Count ?? 0}  " +
                $"Sources={srcList?.Count ?? 0}  " +
                $"Maps={mapList?.Count ?? 0}",
                "ConfigResolver");
        }
        // ============================================================
        // SECTION 3: HELPERS
        // ============================================================

        /// <summary>
        /// Safely deserializes a JObject to T. Delegates to
        /// <see cref="JsonSafeParser.TryDeserialize{T}"/> so the failure-handling
        /// policy (logging format, fallback strategy) lives in one place.
        /// Kept as a private member of this class for backward compatibility
        /// with existing callers.
        /// </summary>
        /// <remarks>
        /// Returns new T() on any error — never throws.
        /// </remarks>
        private static T SafeDeserialize<T>(
            JObject obj,
            ILoggerService logger = null,
            string context = "",
            string targetBag = "") where T : class, new()
        {
            return JsonSafeParser.TryDeserialize<T>(
                obj, context: context, targetBag: targetBag, logger: logger);
        }

        // ─────────────────────────────────────────────────────────────────────────────
        // PRIVATE UTILITY
        // ─────────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Truncates a string for safe display in log lines.
        /// Prevents extremely long JSON values from flooding the log file.
        /// </summary>
        private static string Truncate(string s, int maxLen)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= maxLen) return s;
            return s.Substring(0, maxLen) + "…";
        }
    }
}