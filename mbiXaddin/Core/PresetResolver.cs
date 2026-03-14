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
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Linq;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Models;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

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
        /// Never throws — returns default(T) on error.
        /// </summary>
        /// <typeparam name="T">Target config type (e.g., ColumnUxConfig)</typeparam>
        /// <param name="rawJson">The _RAW string from the entity</param>
        /// <param name="presets">Available preset groups (from MetadataOrchestrator)</param>
        /// <param name="targetBag">
        ///   Optional: filter preset properties by TARGET_BAG.
        ///   Pass null to accept all properties regardless of TARGET_BAG.
        /// </param>
        public static T Resolve<T>(
            string rawJson,
            IReadOnlyDictionary<string, PresetGroup> presets,
            string targetBag = null) where T : class, new()
        {
            // Empty → default config
            if (string.IsNullOrWhiteSpace(rawJson))
                return new T();

            try
            {
                string trimmed = rawJson.Trim();

                // Not JSON → skip
                if (!trimmed.StartsWith("{"))
                    return new T();

                var localObj = JObject.Parse(trimmed);

                // Check for $preset reference
                string presetKey = localObj.Value<string>("$preset");

                if (!string.IsNullOrWhiteSpace(presetKey) && presets != null)
                {
                    // Build base from preset
                    var baseObj = BuildPresetJson(presetKey, presets, targetBag);

                    // Remove $preset key before merge (it's not a real property)
                    localObj.Remove("$preset");

                    // Merge: local overrides win over preset
                    if (localObj.Count > 0)
                    {
                        baseObj.Merge(localObj, new JsonMergeSettings
                        {
                            MergeArrayHandling = MergeArrayHandling.Replace,
                            MergeNullValueHandling = MergeNullValueHandling.Ignore
                        });
                    }

                    return SafeDeserialize<T>(baseObj);
                }

                // No preset → direct JSON
                return SafeDeserialize<T>(localObj);
            }
            catch
            {
                return new T();
            }
        }

        // ============================================================
        // SECTION 2: BATCH RESOLVE — ALL ENTITIES IN A CONTEXT
        // ============================================================

        /// <summary>
        /// Resolves all _RAW bags for a TableDefinitionEntity.
        /// Mutates the entity in place (sets .UX_CONFIG and .SYS_CONFIG).
        /// </summary>
        public static void ResolveDefinition(
            TableDefinitionEntity def,
            IReadOnlyDictionary<string, PresetGroup> presets)
        {
            if (def == null) return;

            def.UX_CONFIG = Resolve<TableUxConfig>(
                def.UX_CONFIG_RAW, presets, "UX_CONFIG");

            def.SYS_CONFIG = Resolve<TableSysConfig>(
                def.SYS_CONFIG_RAW, presets, "SYS_CONFIG");
        }

        /// <summary>
        /// Resolves all _RAW bags for a SchemaRuleEntity.
        /// Mutates the entity in place.
        /// </summary>
        public static void ResolveColumn(
            SchemaRuleEntity col,
            IReadOnlyDictionary<string, PresetGroup> presets)
        {
            if (col == null) return;

            col.UX_CONFIG = Resolve<ColumnUxConfig>(
                col.UX_CONFIG_RAW, presets, "UX_CONFIG");

            col.LOGIC_CONFIG = Resolve<ColumnLogicConfig>(
                col.LOGIC_CONFIG_RAW, presets, "LOGIC_CONFIG");
        }

        /// <summary>
        /// Resolves the CONTEXT_PROPS_RAW bag for a DataSourceEntity.
        /// Mutates the entity in place.
        /// </summary>
        public static void ResolveSource(
            DataSourceEntity source,
            IReadOnlyDictionary<string, PresetGroup> presets)
        {
            if (source == null) return;

            source.CONTEXT_PROPS = Resolve<SourceContextProps>(
                source.CONTEXT_PROPS_RAW, presets, "CONTEXT_PROPS");
        }

        /// <summary>
        /// Resolves the PROCESS_CONFIG_RAW bag for a DataMapEntity.
        /// Mutates the entity in place.
        /// </summary>
        public static void ResolveMap(
            DataMapEntity map,
            IReadOnlyDictionary<string, PresetGroup> presets)
        {
            if (map == null) return;

            map.PROCESS_CONFIG = Resolve<MapProcessConfig>(
                map.PROCESS_CONFIG_RAW, presets, "PROCESS_CONFIG");
        }

        /// <summary>
        /// Resolves ALL _RAW bags for all entities in a context.
        /// Call this once after building the context graph (Phase 2.5 in MetadataOrchestrator).
        /// </summary>
        public static void ResolveAll(
            TableDefinitionEntity definition,
            IEnumerable<SchemaRuleEntity> columns,
            IEnumerable<DataSourceEntity> sources,
            IEnumerable<DataMapEntity> maps,
            IReadOnlyDictionary<string, PresetGroup> presets)
        {
            if (presets == null || presets.Count == 0)
            {
                // No presets available — still resolve direct JSON (without preset lookup)
                var empty = new Dictionary<string, PresetGroup>();
                presets = empty;
            }

            // 1. Definition
            ResolveDefinition(definition, presets);

            // 2. Columns
            if (columns != null)
                foreach (var col in columns)
                    ResolveColumn(col, presets);

            // 3. Sources
            if (sources != null)
                foreach (var src in sources)
                    ResolveSource(src, presets);

            // 4. Maps
            if (maps != null)
                foreach (var map in maps)
                    ResolveMap(map, presets);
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
        /// Returns new T() on any error.
        /// </summary>
        private static T SafeDeserialize<T>(JObject obj) where T : class, new()
        {
            if (obj == null || !obj.HasValues)
                return new T();

            try
            {
                return obj.ToObject<T>() ?? new T();
            }
            catch
            {
                return new T();
            }
        }
    }
}