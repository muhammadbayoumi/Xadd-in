/*
 * Executes a TRANSFORM_CHAIN from SYS_DATA_MAP on a raw string value.
 * Takes raw text + pipe-separated command list → returns the cleaned value.
 *
 * Example:
 *   input:  "  1,234.56 $ "
 *   chain:  "TRIM|TO_DECIMAL"
 *   output: 1234.56 (decimal)
 *
 * SECTIONS:
 *   1. ApplyTransformChain  — main entry: splits the chain and applies each command
 *   2. ApplySingle          — applies one command to the current value
 *   3. Transform Methods    — individual command implementations
 *   4. SubstringConfig      — helper for SUBSTRING command parsing
 *
 * LOG STRATEGY:
 *   Unknown commands  → logWarning callback (passed from DataIngestionService)
 *   JSON_EXTRACT      → uses Newtonsoft.Json JToken.SelectToken — supports nested paths
 *   Silent failures   → return null, caller decides what to do (NullStrategy)
 */

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using mbiXaddin.Core.Constants;
using Newtonsoft.Json.Linq;   // JToken — replaces hand-rolled Regex in JSON_EXTRACT
// System.Text.RegularExpressions removed — no longer needed after JSON_EXTRACT fix

namespace mbiXaddin.Core.Utils
{
    /// <summary>
    /// Executes the transformation chain (TRANSFORM_CHAIN).
    /// Static — no need to create an instance.
    /// </summary>
    public static class DataSanitizer
    {
        // Internal constants
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        // JsonKeyRegex removed — JSON_EXTRACT now uses JToken.SelectToken (Newtonsoft.Json)

        // TRANSFORM_CHAIN is constant per SYS_DATA_MAP mapping but ApplyTransformChain runs once per cell,
        // so the split+trim of the chain is memoized by the raw chain string. The distinct-chain set is
        // small and config-bounded, so the cache stays tiny.
        private static readonly ConcurrentDictionary<string, string[]> ChainCache =
            new ConcurrentDictionary<string, string[]>();


        // =============================================================
        // SECTION 1: Main entry
        // =============================================================

        /// <summary>
        /// Splits TRANSFORM_CHAIN and applies each command in order to the value.
        /// </summary>
        /// <param name="rawValue">Raw text from the external source.</param>
        /// <param name="transformChain">
        ///   Pipe-separated command list. Example: "TRIM|TO_DECIMAL" or "SUBSTRING:0:5|UPPER"
        /// </param>
        /// <param name="unknownCommandCallback">
        ///   Optional. Called when an unrecognised command is encountered.
        ///   Receives: (commandName, currentValue) → object
        ///   If it returns null the current value is kept unchanged.
        /// </param>
        /// <param name="logWarning">
        ///   Optional. Called with a warning message for unknown commands.
        ///   Wired to ILoggerService.LogWarning by DataIngestionService.
        ///   Kept as Action&lt;string&gt; (not ILoggerService) so DataSanitizer stays
        ///   infrastructure-free and fully unit-testable.
        /// </param>
        /// <returns>The transformed value, or null on failure.</returns>
        public static object ApplyTransformChain(
            string rawValue,
            string transformChain,
            Func<string, object, object> unknownCommandCallback = null,
            Action<string> logWarning = null)
        {
            if (string.IsNullOrWhiteSpace(transformChain))
                return rawValue;

            object current = rawValue;

            // Chain parse (split + trim) is memoized: it is identical for every cell of a given mapping.
            string[] commands = ChainCache.GetOrAdd(transformChain, ParseChain);

            foreach (string cmd in commands)
                current = ApplySingle(cmd, current, unknownCommandCallback, logWarning);

            return current;
        }

        /// <summary>Splits a TRANSFORM_CHAIN into its trimmed, non-empty commands. Pure — memoized by ChainCache.</summary>
        private static string[] ParseChain(string transformChain)
        {
            string[] raw = transformChain.Split(
                new[] { SystemConstants.Transforms.ChainSeparator },
                StringSplitOptions.RemoveEmptyEntries);

            var commands = new List<string>(raw.Length);
            foreach (string cmd in raw)
            {
                string trimmed = cmd.Trim();
                if (trimmed.Length > 0) commands.Add(trimmed);
            }
            return commands.ToArray();
        }

        // =============================================================
        // SECTION 2: Apply a single command
        // =============================================================

        /// <summary>
        /// Applies a single command to the current value.
        /// </summary>
        private static object ApplySingle(
            string command,
            object current,
            Func<string, object, object> unknownCallback,
            Action<string> logWarning = null)
        {
            // Extract the command name and parameters (e.g. SUBSTRING:0:5)
            string cmdUpper = command.ToUpperInvariant();
            string cmdName = cmdUpper.Contains(":")
                ? cmdUpper.Substring(0, cmdUpper.IndexOf(':'))
                : cmdUpper;

            switch (cmdName)
            {
                // --- String ---
                case "TRIM":
                    return ApplyTrim(current);

                case "UPPER":
                    return ApplyUpper(current);

                case "LOWER":
                    return ApplyLower(current);

                // --- Type conversion ---
                case "TO_DECIMAL":
                    return ApplyToDecimal(current);

                case "TO_INT":
                    return ApplyToInt(current);

                case "TO_DATE":
                    return ApplyToDate(current);

                case "TO_BOOL":
                    return ApplyToBool(current);

                // --- Arithmetic ---
                case "ABS":
                    return ApplyAbs(current);

                // --- Advanced string ---
                case "SUBSTRING":
                    return ApplySubstring(command, current);

                case "JSON_EXTRACT":
                    return ApplyJsonExtract(command, current);

                // --- Unknown ---
                default:
                    if (unknownCallback != null)
                    {
                        object result = unknownCallback(cmdName, current);
                        return result ?? current;
                    }

                    // Unknown command — log via the caller-supplied warning action.
                    // In production this wires to ILoggerService.LogWarning in DataIngestionService.
                    // In unit tests it can be left null (silent) or captured for assertions.
                    logWarning?.Invoke(
                        $"[{SystemConstants.ErrorCodes.UnknownTransform}] " +
                        $"Unknown transform command: '{cmdName}'. " +
                        $"Supported commands: " +
                        $"TRIM | UPPER | LOWER | TO_DECIMAL | TO_INT | TO_DATE | TO_BOOL | " +
                        $"ABS | SUBSTRING:start[:length] | JSON_EXTRACT:key. " +
                        $"Value passed through unchanged.");

                    return current;
            }
        }

        // =============================================================
        // SECTION 3: Execute each command
        // =============================================================

        // --- TRIM ---
        private static object ApplyTrim(object value)
        {
            if (value is string s) return s.Trim();
            return value;
        }

        // --- UPPER ---
        private static object ApplyUpper(object value)
        {
            if (value is string s) return s.ToUpperInvariant();
            return value;
        }

        // --- LOWER ---
        private static object ApplyLower(object value)
        {
            if (value is string s) return s.ToLowerInvariant();
            return value;
        }

        // --- TO_DECIMAL ---
        private static object ApplyToDecimal(object value)
        {
            if (value == null) return null;

            // If already decimal
            if (value is decimal d) return d;

            // Convert from text
            string str = value.ToString();
            decimal? result = SmartConverter.ToDecimal(str);
            return result.HasValue ? (object)result.Value : null;
        }

        // --- TO_INT ---
        private static object ApplyToInt(object value)
        {
            if (value == null) return null;

            if (value is int i) return i;
            if (value is decimal dec) return (int)dec;

            string str = value.ToString().Trim();
            if (int.TryParse(str, NumberStyles.Integer, Invariant, out int parsed))
                return parsed;

            // Attempt via decimal first
            decimal? d = SmartConverter.ToDecimal(str);
            return d.HasValue ? (object)(int)d.Value : null;
        }

        // --- TO_DATE ---
        private static object ApplyToDate(object value)
        {
            if (value == null) return null;

            if (value is DateTime dt) return dt;

            string str = value.ToString().Trim();
            DateTime? result = SmartConverter.ToDateTime(str);

            // Returns the text in database format
            return result.HasValue
                ? result.Value.ToString(SystemConstants.Formats.DbDateOnly)
                : null;
        }

        // --- TO_BOOL ---
        private static object ApplyToBool(object value)
        {
            if (value == null) return null;

            if (value is bool b) return b;
            if (value is int iVal) return iVal != 0;

            string str = value.ToString().Trim();
            bool? result = SmartConverter.IsTrue(str);

            // SQLite stores Bool as 0/1
            return result.HasValue ? (object)(result.Value ? 1 : 0) : null;
        }

        // --- ABS ---
        private static object ApplyAbs(object value)
        {
            if (value == null) return null;

            if (value is decimal dec) return Math.Abs(dec);
            if (value is int i) return Math.Abs(i);
            if (value is double dbl) return Math.Abs(dbl);
            if (value is float flt) return Math.Abs(flt);
            if (value is long lng) return Math.Abs(lng);

            // Attempt conversion from text
            string str = value.ToString().Trim();
            decimal? d = SmartConverter.ToDecimal(str);
            return d.HasValue ? (object)Math.Abs(d.Value) : value;
        }

        // --- SUBSTRING ---
        // Command format: "SUBSTRING:start" or "SUBSTRING:start:length"
        // Example: "SUBSTRING:0:3" takes the first 3 characters
        private static object ApplySubstring(string command, object value)
        {
            if (value == null) return null;

            string str = value.ToString();
            if (str.Length == 0) return str;

            var config = ParseSubstringConfig(command);
            if (config == null) return value;

            int start = Math.Max(0, Math.Min(config.Start, str.Length));

            if (config.Length.HasValue)
            {
                int length = Math.Min(config.Length.Value, str.Length - start);
                return length > 0 ? str.Substring(start, length) : string.Empty;
            }

            return str.Substring(start);
        }

        // JSON_EXTRACT command format: "JSON_EXTRACT:key" or "JSON_EXTRACT:address.city" (nested path)
        // Examples:
        //   JSON_EXTRACT:Currency          → extracts top-level key "Currency"
        //   JSON_EXTRACT:address.city      → extracts nested value via JSONPath
        //   JSON_EXTRACT:prices[0].amount  → extracts first array element property
        //
        // WHY Newtonsoft.Json instead of the old hand-rolled Regex?
        //   The Regex approach broke on: nested objects, arrays, numeric values without quotes,
        //   keys containing special characters, and multi-line JSON.
        //   JToken.SelectToken() handles all of these correctly and is already a project dependency.
        private static object ApplyJsonExtract(string command, object value)
        {
            if (value == null) return null;

            string json = value.ToString().Trim();
            if (json.Length < 3) return null;

            // Extract the key/path from command: "JSON_EXTRACT:Currency" → "Currency"
            string key = null;
            int colonIdx = command.IndexOf(':');
            if (colonIdx >= 0 && colonIdx < command.Length - 1)
                key = command.Substring(colonIdx + 1).Trim();

            if (string.IsNullOrWhiteSpace(key)) return null;

            try
            {
                var token = JToken.Parse(json);

                // SelectToken supports JSONPath (e.g. "address.city", "prices[0].amount")
                // Falls back to direct key lookup for simple cases
                var found = token.SelectToken(key, errorWhenNoMatch: false)
                            ?? (token is JObject obj ? obj[key] : null);

                if (found == null) return null;

                // Return the most appropriate CLR type
                switch (found.Type)
                {
                    case JTokenType.Integer: return found.Value<long>();
                    case JTokenType.Float: return found.Value<decimal>();
                    case JTokenType.Boolean: return found.Value<bool>() ? 1 : 0;
                    case JTokenType.Null: return null;
                    default: return found.Value<string>();
                }
            }
            catch
            {
                // Invalid JSON in the cell value — return null silently.
                // The caller's ErrorStrategy (Skip / UseDefault / Fail) handles it.
                return null;
            }
        }

        // =============================================================
        // SECTION 4: SUBSTRING configuration
        // =============================================================

        private sealed class SubstringConfig
        {
            public int Start { get; set; }
            public int? Length { get; set; }
        }

        /// <summary>Parses the SUBSTRING command and returns the configuration.</summary>
        private static SubstringConfig ParseSubstringConfig(string command)
        {
            // Format: "SUBSTRING:0" or "SUBSTRING:0:5"
            string[] parts = command.Split(':');

            if (parts.Length < 2) return null;

            if (!int.TryParse(parts[1].Trim(), out int start))
                return null;

            var config = new SubstringConfig { Start = start };

            if (parts.Length >= 3 && int.TryParse(parts[2].Trim(), out int length))
                config.Length = length;

            return config;
        }
    }
}