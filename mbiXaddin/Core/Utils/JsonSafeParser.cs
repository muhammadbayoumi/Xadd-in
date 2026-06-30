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
//      // Validate() method (boolean check + error message):
//      if (!JsonSafeParser.IsValidJson<List<LinkedEntityRef>>(
//              LINKED_VIEWS_RAW, out string err))
//      {
//          yield return ValidationResult.Warn(
//              nameof(LINKED_VIEWS_RAW),
//              $"ExportView '{VIEW_KEY}': {err}",
//              SystemConstants.ErrorCodes.InvalidFormat);
//      }
//
//      // ConfigResolver (JObject → typed config with full context):
//      var config = JsonSafeParser.TryDeserialize<ExportConfig>(
//          mergedObj, logger: _log, context: presetKey, targetBag: "Export");
// ============================================================================

using System;
using System.Diagnostics;
using mbiXaddin.Infrastructure.Logging;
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
        // SECTION 3: Validation helpers (Validate() methods)
        // ─────────────────────────────────────────────────────────────────

        /// <summary>
        /// Returns true if the input parses successfully as
        /// <typeparamref name="T"/>. On failure, returns false and sets
        /// <paramref name="errorMessage"/> to a user-friendly description.
        /// </summary>
        /// <remarks>
        /// Use this in <c>Validate()</c> methods that need to report a
        /// validation failure rather than silently fall back. The error
        /// message is suitable to embed in a <c>ValidationResult.Warn</c>
        /// payload.
        /// 
        /// Empty input is treated as VALID (caller decides if empty is
        /// acceptable based on whether the field is optional).
        /// </remarks>
        public static bool IsValidJson<T>(string rawJson, out string errorMessage)
            where T : class
        {
            errorMessage = null;

            // Empty/null is not a parse error — caller decides if it's required.
            if (string.IsNullOrWhiteSpace(rawJson))
                return true;

            try
            {
                var parsed = JsonConvert.DeserializeObject<T>(rawJson);
                // Note: parsed can be null if JSON is "null" literal —
                // we treat that as valid since deserialization succeeded.
                return true;
            }
            catch (JsonException ex)
            {
                errorMessage = $"Expected {typeof(T).Name}, got: {ex.Message}";
                return false;
            }
            catch (Exception ex)
            {
                errorMessage = $"Unexpected error parsing {typeof(T).Name}: {ex.Message}";
                return false;
            }
        }

        // ─────────────────────────────────────────────────────────────────
        // SECTION 4: JToken parsing (ConfigResolver nested JSON detection)
        // ─────────────────────────────────────────────────────────────────

        /// <summary>
        /// Safely parses a string as a <see cref="JToken"/>. Returns null
        /// if the input is not valid JSON. Unlike <see cref="TryParse{T}"/>,
        /// this does NOT log because callers (e.g. ConfigResolver's nested
        /// JSON detection) intentionally probe whether a string IS JSON.
        /// </summary>
        /// <remarks>
        /// USE CASE:
        ///   ConfigResolver scans preset values that LOOK LIKE JSON
        ///   (start with '{' or '['). A failure here means "this string
        ///   that looked like JSON is actually plain text" — that's not
        ///   an error worth logging, the caller has a fallback path.
        /// </remarks>
        public static JToken TryParseToken(string rawJson)
        {
            if (string.IsNullOrWhiteSpace(rawJson))
                return null;

            try
            {
                return JToken.Parse(rawJson);
            }
            catch (JsonException)
            {
                // Caller will treat as plain string — not a logged failure.
                return null;
            }
            catch (Exception)
            {
                // Defensive — same outcome.
                return null;
            }
        }

        // ─────────────────────────────────────────────────────────────────
        // SECTION 5: Internal logging helper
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