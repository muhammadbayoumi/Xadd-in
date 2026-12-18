// ============================================================================
// FILE:        JsonSafeParser.cs
// NAMESPACE:   mbiXaddin.Core.Utils
// PURPOSE:     Single source of truth for safe JSON parsing across the add-in.
//              Replaces ad-hoc try/catch+empty-catch patterns scattered in
//              entity getters, Validate() methods, ConfigResolver, and others.
//
// DESIGN GOAL: Eliminate the silent JSON parse failures that hid real data
//              issues from users. Every call here either returns a sensible
//              default OR records the failure with enough context to find
//              the offending row in Google Sheets.
//
// THREAD-SAFE: All methods are pure functions over their inputs.
//              No shared state. Safe for concurrent calls.
//
// USAGE:
//      // Entity getter (string → typed config):
//      _exportConfig = JsonSafeParser.TryParse<ExportConfig>(
//          EXPORT_CONFIG_RAW, ENTITY_KEY, "EXPORT_CONFIG");
//
//      // Validate() methods use ConfigValidator.ValidateBag<T> (Core.Configuration) —
//      // it yields ValidationResult findings with line/position + unknown-key checks.
//
//      // ConfigResolver (JObject → typed config with full context):
//      var config = JsonSafeParser.TryDeserialize<ExportConfig>(
//          mergedObj, logger: _log, context: presetKey, targetBag: "Export");
// ============================================================================

using System;
using System.Diagnostics;
using mbiXaddin.Core.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace mbiXaddin.Core.Utils
{
    /// <summary>
    /// Centralized helper for safe JSON parsing operations.
    /// Replaces empty <c>catch { }</c> patterns and ensures every parse
    /// failure is observable.
    /// </summary>
    /// <remarks>
    /// WHY THIS CLASS EXISTS:
    ///   Prior to this helper, JSON parse failures in 9+ locations across
    ///   entities, ConfigResolver, and validators were silently swallowed
    ///   by <c>catch { }</c> blocks. A user with a malformed JSON cell
    ///   in Google Sheets would see broken behavior (missing footer,
    ///   missing aliases, etc.) with no diagnostic trail.
    ///
    ///   This helper centralizes the pattern, ensures every failure is
    ///   logged or reported, and gives a single place to evolve the
    ///   error-handling policy (e.g. add telemetry, change preview length).
    /// </remarks>
    public static class JsonSafeParser
    {
        // ─────────────────────────────────────────────────────────────────
        // CONSTANTS
        // ─────────────────────────────────────────────────────────────────

        /// <summary>
        /// Maximum length of the raw JSON preview included in error messages.
        /// Long enough to identify the issue, short enough to avoid flooding
        /// log files when a multi-KB blob is malformed.
        /// </summary>
        private const int PreviewLength = 80;

        /// <summary>
        /// Source name used when logging from this helper.
        /// </summary>
        private const string SourceName = "JsonSafeParser";

        // ─────────────────────────────────────────────────────────────────
        // SECTION 1: String → T (entity getters)
        // ─────────────────────────────────────────────────────────────────

        /// <summary>
        /// Safely deserializes a JSON string to <typeparamref name="T"/>.
        /// Never throws — returns <c>new T()</c> on any failure.
        /// </summary>
        /// <typeparam name="T">Target type, must have parameterless constructor.</typeparam>
        /// <param name="rawJson">The JSON string to parse. Null/empty/whitespace
        /// returns <c>new T()</c> without logging (treated as "not provided").</param>
        /// <param name="entityKey">The entity that owns this JSON (for log context).
        /// Pass the ENTITY_KEY/VIEW_KEY/SOURCE_KEY of the offending row.</param>
        /// <param name="fieldName">The Sheet column being parsed
        /// (e.g. "EXPORT_CONFIG", "ALIASES_RAW"). Helps users locate the cell.</param>
        /// <param name="logger">Optional logger. If null, falls back to
        /// <see cref="Debug.WriteLine"/> so failures are still observable
        /// in Visual Studio's Output window during development.</param>
        /// <returns>Parsed instance, or <c>new T()</c> on failure.</returns>
        public static T TryParse<T>(
            string rawJson,
            string entityKey,
            string fieldName,
            ILoggerService logger = null) where T : class, new()
        {
            // Empty input is not an error — many fields are optional.
            if (string.IsNullOrWhiteSpace(rawJson))
                return new T();

            try
            {
                T result = JsonConvert.DeserializeObject<T>(rawJson);
                return result ?? new T();
            }
            catch (JsonException ex)
            {
                LogParseFailure(entityKey, fieldName, rawJson, ex, logger);
                return new T();
            }
            catch (Exception ex)
            {
                // Catch-all for unexpected exception types (e.g. from a
                // custom converter). Same handling — log and fall back.
                LogParseFailure(entityKey, fieldName, rawJson, ex, logger);
                return new T();
            }
        }

        /// <summary>
        /// Same as <see cref="TryParse{T}(string, string, string, ILoggerService)"/>, but logs nothing: the
        /// failure comes back in <paramref name="failure"/> (null on success) for a caller that reports it
        /// itself — an entity, which has no logger, turns it into a validation finding (#700).
        /// </summary>
        public static T TryParse<T>(string rawJson, out string failure) where T : class, new()
        {
            failure = null;
            if (string.IsNullOrWhiteSpace(rawJson))
                return new T();

            try
            {
                return JsonConvert.DeserializeObject<T>(rawJson) ?? new T();
            }
            catch (Exception ex)
            {
                failure = ex.Message;
                return new T();
            }
        }

        // ─────────────────────────────────────────────────────────────────
        // SECTION 2: JObject → T (ConfigResolver)
        // ─────────────────────────────────────────────────────────────────

        /// <summary>
        /// Safely deserializes a <see cref="JObject"/> to
        /// <typeparamref name="T"/>. Used by ConfigResolver after merging
        /// raw values into a JObject — at that stage the failure mode is
        /// usually a PROP_KEY mismatch with C# property names rather than
        /// invalid JSON syntax.
        /// </summary>
        /// <param name="obj">The JObject to deserialize. Null or empty
        /// returns <c>new T()</c> without logging.</param>
        /// <param name="context">Context string for the log message — usually
        /// the preset key being resolved.</param>
        /// <param name="targetBag">Which property bag the result targets
        /// ("Export", "Sys", "Ux", "Ribbon"). Helps narrow down the offending
        /// PROP_KEY when multiple bags share property names.</param>
        public static T TryDeserialize<T>(
            JObject obj,
            string context = "",
            string targetBag = "",
            ILoggerService logger = null) where T : class, new()
        {
            if (obj == null || !obj.HasValues)
                return new T();

            try
            {
                return obj.ToObject<T>() ?? new T();
            }
            catch (Exception ex)
            {
                // This usually means a JSON property name in the _RAW config bag
                // does not match any property in the target C# class — a data
                // entry mistake the user can fix in the Sheet.
                string contextSuffix = string.IsNullOrEmpty(context)
                    ? string.Empty : $" (context='{context}')";
                string bagSuffix = string.IsNullOrEmpty(targetBag)
                    ? string.Empty : $" (bag='{targetBag}')";

                string message =
                    $"[ERR_FORMAT] Failed to deserialize JObject into {typeof(T).Name}" +
                    $"{contextSuffix}{bagSuffix} — {ex.Message}. " +
                    $"Check that the JSON property names in the config bag exactly match " +
                    $"the C# property names of {typeof(T).Name}. " +
                    $"Falling back to default {typeof(T).Name}.";

                if (logger != null)
                    logger.LogWarning(message, SourceName);
                else
                    Debug.WriteLine($"[{SourceName}] {message}");

                return new T();
            }
        }

        // ─────────────────────────────────────────────────────────────────
        // SECTION 3: Internal logging helper
        // ─────────────────────────────────────────────────────────────────

        /// <summary>
        /// Logs a parse failure with consistent formatting across all
        /// callers. Falls back to <see cref="Debug.WriteLine"/> when no
        /// logger is provided so failures stay observable in Visual Studio
        /// Output window during local development.
        /// </summary>
        private static void LogParseFailure(
            string entityKey,
            string fieldName,
            string rawJson,
            Exception ex,
            ILoggerService logger)
        {
            string preview = (rawJson != null && rawJson.Length > PreviewLength)
                ? rawJson.Substring(0, PreviewLength) + "..."
                : rawJson ?? "<null>";

            // Sanitize control chars so the preview stays on one line in logs.
            preview = preview.Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t");

            string safeEntity = string.IsNullOrEmpty(entityKey) ? "<unknown>" : entityKey;
            string safeField = string.IsNullOrEmpty(fieldName) ? "<unknown>" : fieldName;

            string message =
                $"JSON parse failed for ENTITY_KEY='{safeEntity}', " +
                $"FIELD='{safeField}'. Preview: '{preview}'. Error: {ex.Message}";

            if (logger != null)
                logger.LogWarning(message, SourceName);
            else
                Debug.WriteLine($"[{SourceName}] {message}");
        }
    }
}