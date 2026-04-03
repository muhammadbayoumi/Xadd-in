/* ========================================================================================================
 * FILE: PresetResolver.cs
 * NAMESPACE: mbiXaddin.Core.Configuration
 * --------------------------------------------------------------------------------------------------------
 * Resolves raw JSON bags (_RAW properties) into strongly-typed config objects.
 *
 * WHAT IT DOES:
 *   Takes a raw JSON string like: {"$preset":"COL_PRICE","Width":200}
 *   Finds the PresetGroup "COL_PRICE" → {Width:15, Format:"#,##0.00", Align:"Right"}
 *   Merges: preset values first, then local overrides win.
 *   Returns: ColumnUxConfig { Width=200, Format="#,##0.00", Align="Right" }
 *
 * SUPPORTED INPUTS:
 *   1. Pure preset:    {"$preset":"COL_PRICE"}
 *   2. Pure direct:    {"Width":120,"Format":"#,##0.00"}
 *   3. Mixed:          {"$preset":"COL_PRICE","Width":200}   ← Width overrides preset
 *   4. Null/empty:     null or "" → returns default config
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
 *   - Uses JObject merge (MergeArrayHandling.Replace) for clean override semantics
 *   - ILoggerService passed as optional parameter — null = silent mode (backward compatible)
 *   - All silent failures now logged: missing preset, broken JSON, deserialize failure 
 *   ======================================================================================================== */

using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Models;
using mbiXaddin.Infrastructure.Logging;  // ILoggerService — passed as optional param
using mbiXaddin.Infrastructure.Pipeline;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;

namespace mbiXaddin.Core.Configuration
{
    public static class PresetResolver
    {
        // ============================================================
        // SECTION 1: RESOLVE SINGLE RAW → CONFIG
        // ============================================================

        /// <summary>
        /// Resolves a raw JSON string into a strongly-typed config object.
        /// Handles: null, empty, pure preset, pure JSON, mixed.
        /// Never throws — returns default(T) on any error and logs the failure.
        /// </summary>
        /// <param name="logger">Optional — pass from MetadataOrchestrator for full traceability.</param>
        public static T Resolve<T>(
            string rawJson,
            IReadOnlyDictionary<string, PresetGroup> presets,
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
                // Common mistake: user types the preset name directly instead of {"$preset":"NAME"}
                if (!trimmed.StartsWith("{"))
                {
                    logger?.LogWarning(
                        $"[PresetResolver] [ERR_FORMAT] Cannot resolve {typeName} " +
                        $"(bag='{targetBag ?? "any"}'): raw value does not start with '{{'. " +
                        $"Got: '{Truncate(trimmed, 60)}'. " +
                        $"If this is a preset name, wrap it: {{\"$preset\":\"{trimmed}\"}}. " +
                        $"Falling back to default {typeName}.",
                        "PresetResolver");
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
                        $"[PresetResolver] [ERR_FORMAT] Failed to parse JSON for {typeName} " +
                        $"(bag='{targetBag ?? "any"}'). " +
                        $"JSON content: '{Truncate(trimmed, 80)}'. " +
                        $"Parse error: {parseEx.Message}. " +
                        $"Falling back to default {typeName}.",
                        "PresetResolver");
                    session?.LogPresetFail("JSON_PARSE",
                        $"Failed to parse JSON for {typeName}. " +
                        $"Content: '{Truncate(trimmed, 80)}'. Error: {parseEx.Message}.");
                    return new T();
                }
                // ── Check for $preset reference ───────────────────────────────────────
                string presetKey = localObj.Value<string>("$preset");

                if (!string.IsNullOrWhiteSpace(presetKey) && presets != null)
                {
                    // Warn if preset is referenced but not found in SYS_CONFIG_PRESETS
                    if (!presets.ContainsKey(presetKey))
                    {
                        logger?.LogWarning(
                            $"[PresetResolver] [ERR_PRESET] Preset '{presetKey}' not found in " +
                            $"SYS_CONFIG_PRESETS (bag='{targetBag ?? "any"}', target={typeName}). " +
                            $"Check the PRESET_KEY spelling in the Google Sheet. " +
                            $"Falling back to default {typeName}.",
                            "PresetResolver");
                        session?.LogPresetMissing(presetKey,
                            $"{typeName}.{targetBag ?? "unknown"}");
                        return new T();
                    }
                    var baseObj = BuildPresetJson(presetKey, presets, targetBag);
                    localObj.Remove("$preset");

                    // Apply local overrides on top of preset values
                    if (localObj.Count > 0)
                    {
                        baseObj.Merge(localObj, new JsonMergeSettings
                        {
                            MergeArrayHandling = MergeArrayHandling.Replace,
                            MergeNullValueHandling = MergeNullValueHandling.Ignore
                        });
                    }

                    var result = SafeDeserialize<T>(baseObj, logger, presetKey, targetBag);

                    logger?.LogTrace(
                                            $"[PresetResolver] Preset '{presetKey}' → {typeName} resolved. " +
                                            $"Properties applied: {baseObj.Count}" +
                                            (localObj.Count > 0
                                                ? $" + {localObj.Count} local override(s)"
                                                : string.Empty),
                                            "PresetResolver");

                    session?.LogPresetOk(presetKey, targetBag ?? "unknown",
                        baseObj.Count + localObj.Count);

                    return result;
                }

                // ── No preset → direct JSON ───────────────────────────────────────────
                var directResult = SafeDeserialize<T>(localObj, logger, "direct-json", targetBag);

                logger?.LogTrace(
                    $"[PresetResolver] Direct JSON → {typeName} resolved. " +
                    $"Properties applied: {localObj.Count} (bag='{targetBag ?? "any"}')",
                    "PresetResolver");

                return directResult;
            }
            catch (Exception ex)
            {
                logger?.LogError(
                    $"[PresetResolver] Unexpected error resolving {typeName} " +
                    $"(bag='{targetBag ?? "any"}'). " +
                    $"Raw JSON: '{Truncate(rawJson, 80)}'. " +
                    $"Falling back to default {typeName}.",
                    ex,
                    "PresetResolver");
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
                            IReadOnlyDictionary<string, PresetGroup> presets,
                            ILoggerService logger = null,
                            PipelineSession session = null)
        {
            if (def == null) return;

            def.UX_CONFIG = Resolve<TableUxConfig>(
                def.UX_CONFIG_RAW, presets, "UX_CONFIG", logger, session);

            def.SYS_CONFIG = Resolve<TableSysConfig>(
                def.SYS_CONFIG_RAW, presets, "SYS_CONFIG", logger, session);

            // RIBBON_CONFIG — supports presets for shared button styles
            if (!string.IsNullOrEmpty(def.RIBBON_CONFIG_RAW) &&
                def.RIBBON_CONFIG_RAW.Contains("$preset"))
            {
                def.RIBBON_CONFIG = Resolve<RibbonDisplayConfig>(
                    def.RIBBON_CONFIG_RAW, presets, "RIBBON_CONFIG", logger, session);
            }

            // EXPORT_CONFIG — supports presets for shared footer/linked patterns
            if (!string.IsNullOrEmpty(def.EXPORT_CONFIG_RAW) &&
                def.EXPORT_CONFIG_RAW.Contains("$preset"))
            {
                def.EXPORT_CONFIG = Resolve<ExportConfig>(
                    def.EXPORT_CONFIG_RAW, presets, "EXPORT_CONFIG", logger, session);
            }
        }
        public static void ResolveColumn(
                    SchemaRuleEntity col,
                    IReadOnlyDictionary<string, PresetGroup> presets,
                    ILoggerService logger = null,
                    PipelineSession session = null)
        {
            if (col == null) return;

            col.UX_CONFIG = Resolve<ColumnUxConfig>(
                            col.UX_CONFIG_RAW, presets, "UX_CONFIG", logger, session);

            col.LOGIC_CONFIG = Resolve<ColumnLogicConfig>(
                col.LOGIC_CONFIG_RAW, presets, "LOGIC_CONFIG", logger, session);
        }

        public static void ResolveSource(
                    DataSourceEntity source,
                    IReadOnlyDictionary<string, PresetGroup> presets,
                    ILoggerService logger = null,
                    PipelineSession session = null)
        {
            if (source == null) return;

            source.CONTEXT_PROPS = Resolve<SourceContextProps>(
                            source.CONTEXT_PROPS_RAW, presets, "CONTEXT_PROPS", logger, session);
        }

        public static void ResolveMap(
                    DataMapEntity map,
                    IReadOnlyDictionary<string, PresetGroup> presets,
                    ILoggerService logger = null,
                    PipelineSession session = null)
        {
            if (map == null) return;

            map.PROCESS_CONFIG = Resolve<MapProcessConfig>(
                            map.PROCESS_CONFIG_RAW, presets, "PROCESS_CONFIG", logger, session);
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
                    IReadOnlyDictionary<string, PresetGroup> presets,
                    ILoggerService logger = null,
                    PipelineSession session = null)
        {
            string entityKey = definition?.ENTITY_KEY ?? "UNKNOWN";

            // ── Preset availability check ─────────────────────────────────────────────
            if (presets == null || presets.Count == 0)
            {
                logger?.LogWarning(
                    $"[PresetResolver] ResolveAll for '{entityKey}': " +
                    $"no presets available (SYS_CONFIG_PRESETS may be empty or not yet loaded). " +
                    $"Direct JSON bags will still be resolved. " +
                    $"Any '$preset' references will fall back to default config.",
                    "PresetResolver");
                presets = new Dictionary<string, PresetGroup>();
            }

            var colList = columns?.ToList();
            var srcList = sources?.ToList();
            var mapList = maps?.ToList();

            // ── Resolve each entity type ──────────────────────────────────────────────
            ResolveDefinition(definition, presets, logger, session);

            if (colList != null)
                foreach (var col in colList)
                    ResolveColumn(col, presets, logger, session);

            if (srcList != null)
                foreach (var src in srcList)
                    ResolveSource(src, presets, logger, session);

            if (mapList != null)
                foreach (var map in mapList)
                    ResolveMap(map, presets, logger, session);
            // ── Summary ───────────────────────────────────────────────────────────────
            logger?.LogTrace(
                $"[PresetResolver] ResolveAll complete for '{entityKey}' — " +
                $"Columns={colList?.Count ?? 0}  " +
                $"Sources={srcList?.Count ?? 0}  " +
                $"Maps={mapList?.Count ?? 0}  " +
                $"AvailablePresets={presets.Count}",
                "PresetResolver");
        }
        // ============================================================
        // SECTION 3: HELPERS
        // ============================================================

        /// <summary>
        /// Builds a JObject from a PresetGroup's properties.
        /// Each ConfigPresetEntity becomes a key-value pair using TypedValue.
        /// </summary>
        private static JObject BuildPresetJson(
            string presetKey,
            IReadOnlyDictionary<string, PresetGroup> presets,
            string targetBag)
        {
            var obj = new JObject();

            PresetGroup group;
            if (!presets.TryGetValue(presetKey, out group))
                return obj;

            foreach (var prop in group.Properties.Values)
            {
                // Filter by TARGET_BAG if specified
                if (!string.IsNullOrWhiteSpace(targetBag) &&
                    !string.IsNullOrWhiteSpace(prop.TARGET_BAG) &&
                    !string.Equals(prop.TARGET_BAG, targetBag, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                object typedValue = prop.TypedValue;
                if (typedValue == null) continue;

                // Convert to appropriate JToken
                if (typedValue is string strVal)
                {
                    // Check if it's a nested JSON string
                    string trimStr = strVal.Trim();
                    if (trimStr.StartsWith("{") || trimStr.StartsWith("["))
                    {
                        try
                        {
                            obj[prop.PROP_KEY] = JToken.Parse(trimStr);
                            continue;
                        }
                        catch
                        {
                            // Not valid JSON — treat as plain string
                        }
                    }
                    obj[prop.PROP_KEY] = strVal;
                }
                else if (typedValue is bool boolVal)
                    obj[prop.PROP_KEY] = boolVal;
                else if (typedValue is int intVal)
                    obj[prop.PROP_KEY] = intVal;
                else if (typedValue is decimal decVal)
                    obj[prop.PROP_KEY] = decVal;
                else
                    obj[prop.PROP_KEY] = JToken.FromObject(typedValue);
            }

            return obj;
        }

        /// <summary>
        /// Safely deserializes a JObject to T.
        /// Logs the failure with context if logger is provided.
        /// Returns new T() on any error — never throws.
        /// </summary>
        private static T SafeDeserialize<T>(
            JObject obj,
            ILoggerService logger = null,
            string context = "",
            string targetBag = "") where T : class, new()
        {
            if (obj == null || !obj.HasValues)
                return new T();

            try
            {
                return obj.ToObject<T>() ?? new T();
            }
            catch (Exception ex)
            {
                // This usually means a PROP_KEY in SYS_CONFIG_PRESETS does not match
                // any property name in the target C# class — a data entry mistake.
                logger?.LogWarning(
                    $"[PresetResolver] [ERR_FORMAT] Failed to deserialize JObject into {typeof(T).Name} " +
                    (string.IsNullOrEmpty(context) ? "" : $"(context='{context}') ") +
                    (string.IsNullOrEmpty(targetBag) ? "" : $"(bag='{targetBag}') ") +
                    $"— {ex.Message}. " +
                    $"Check that PROP_KEY values in SYS_CONFIG_PRESETS exactly match " +
                    $"the C# property names of {typeof(T).Name}. " +
                    $"Falling back to default {typeof(T).Name}.",
                    "PresetResolver");
                return new T();
            }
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