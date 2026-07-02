/* ========================================================================================================
 * FILE: ConfigValidator.cs
 * NAMESPACE: mbiXaddin.Core.Configuration
 * --------------------------------------------------------------------------------------------------------
 * Pure, dependency-free validator for the JSON config bags. Emits ValidationResult — the ONE validation
 * model — so findings flow through the existing pipeline (entity Validate() -> ValidationOrchestrator ->
 * ValidationAlertBridge -> persistent alerts -> ETL console) with no parallel result type.
 *
 * FOUR LAYERS (call the ones a bag needs):
 *   L1 Syntax        — ValidateBag: the JSON parses at all (else the whole bag is dropped at runtime).
 *   L2 Unknown keys  — ValidateBag: top-level keys not on the target type = silent typos ("did you mean").
 *   L3 Value ranges  — ValidateAllowed / ValidateHexColor: a value is outside its allowed set.
 *   L4 References     — ValidateLink: a LinkedEntityRef points at an entity/view that exists.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Linq;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Validation;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace mbiXaddin.Core.Configuration
{
    /// <summary>Validates JSON config bags and their values, yielding <see cref="ValidationResult"/> findings.</summary>
    public static class ConfigValidator
    {
        // Error codes — carried into the persistent alerts' CODE column via ValidationAlertBridge.
        public const string CodeInvalidJson = "INVALID_JSON";
        public const string CodeUnknownKey = "UNKNOWN_KEY";
        public const string CodeInvalidValue = "INVALID_VALUE";
        public const string CodeInvalidColor = "INVALID_COLOR";
        public const string CodeBrokenLink = "BROKEN_LINK";

        // ─────────────────────────────────────────────────────────────
        // L1 + L2: JSON syntax and unknown top-level keys
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// Validates a bag's JSON syntax (L1 — Error: the whole bag is dropped at runtime) and flags any
        /// top-level key that is not a property of <typeparamref name="T"/> (L2 — Warning: a typo that
        /// Newtonsoft silently ignores). Empty/null raw is not an error. Pass <c>object</c> as T to run
        /// L1 only (no key checking for an unknown shape).
        /// </summary>
        public static IEnumerable<ValidationResult> ValidateBag<T>(string scope, string rawJson)
            where T : class
        {
            if (string.IsNullOrWhiteSpace(rawJson)) yield break;

            JToken token = null;
            string syntaxError = null;
            try
            {
                token = JToken.Parse(rawJson);
            }
            catch (JsonException ex)
            {
                syntaxError = DescribeSyntaxError(ex);
            }

            if (syntaxError != null)
            {
                yield return ValidationResult.Fail(scope,
                    $"{syntaxError} The whole {scope} bag is ignored at runtime. {SyntaxHint}",
                    CodeInvalidJson);
                yield break;
            }

            // L2 only applies to an object bag with a known target shape.
            if (!(token is JObject root)) yield break;

            var known = KnownKeys(typeof(T));
            if (known.Count == 0) yield break;   // unknown shape (T == object) — skip key check

            foreach (var prop in root.Properties())
            {
                if (known.Contains(prop.Name)) continue;
                string suggestion = Nearest(prop.Name, known);
                string hint = suggestion != null
                    ? $" Did you mean \"{suggestion}\"?"
                    : " This key has no matching setting and is ignored.";
                yield return ValidationResult.Warn($"{scope}.{prop.Name}",
                    $"Unknown key \"{prop.Name}\" — it has no effect.{hint}",
                    CodeUnknownKey);
            }
        }

        // ─────────────────────────────────────────────────────────────
        // L3: value must be in an allowed set / a valid hex color
        // ─────────────────────────────────────────────────────────────

        /// <summary>Flags <paramref name="value"/> when it is set but not in <paramref name="allowed"/> (case-insensitive).</summary>
        public static IEnumerable<ValidationResult> ValidateAllowed(
            string scope, string field, string value, IReadOnlyList<string> allowed)
        {
            if (string.IsNullOrEmpty(value)) yield break;
            if (allowed.Any(a => string.Equals(a, value, StringComparison.OrdinalIgnoreCase))) yield break;

            string suggestion = Nearest(value, allowed);
            string hint = " Allowed: " + string.Join(", ", allowed)
                          + (suggestion != null ? $". Did you mean \"{suggestion}\"?" : ".");
            yield return ValidationResult.Warn(FieldPath(scope, field),
                $"\"{value}\" is not a valid {field} — the default is used instead.{hint}",
                CodeInvalidValue);
        }

        /// <summary>
        /// Flags a RowFilter whose operator is unknown — EvaluateRowFilter's default silently keeps
        /// every row then, so the filter has no effect. Format: "OPERATOR" or "OPERATOR:value"
        /// (mirrors the runtime split: only a colon after position 0 separates operator from value).
        /// </summary>
        public static IEnumerable<ValidationResult> ValidateRowFilter(string scope, string field, string value)
        {
            if (string.IsNullOrWhiteSpace(value)) yield break;

            int colon = value.IndexOf(':');
            string op = (colon > 0 ? value.Substring(0, colon) : value).Trim();

            if (ConfigVocabulary.RowFilterOperators.Any(o => string.Equals(o, op, StringComparison.OrdinalIgnoreCase)))
                yield break;

            string suggestion = Nearest(op, ConfigVocabulary.RowFilterOperators);
            string hint = " Allowed: " + string.Join(", ", ConfigVocabulary.RowFilterOperators)
                          + (suggestion != null ? $". Did you mean \"{suggestion}\"?" : ".");
            yield return ValidationResult.Warn(FieldPath(scope, field),
                $"\"{op}\" is not a valid row-filter operator — the filter is ignored and every row is kept.{hint}",
                CodeInvalidValue);
        }

        /// <summary>Flags <paramref name="value"/> when it is set but not a valid hex color.</summary>
        public static IEnumerable<ValidationResult> ValidateHexColor(string scope, string field, string value)
        {
            if (string.IsNullOrEmpty(value)) yield break;
            if (ConfigVocabulary.IsHexColor(value)) yield break;
            yield return ValidationResult.Warn(FieldPath(scope, field),
                $"\"{value}\" is not a valid color for {field}. Use a hex color like \"#4472C4\".",
                CodeInvalidColor);
        }

        // ─────────────────────────────────────────────────────────────
        // L4: cross-references (linked entity / view must exist)
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// Flags a link whose EntityKey/ViewKey is not present in the supplied known-key sets. A null
        /// set skips that side of the check (e.g. no registry available).
        /// </summary>
        public static IEnumerable<ValidationResult> ValidateLink(
            string scope, LinkedEntityRef link, ISet<string> knownEntityKeys, ISet<string> knownViewKeys)
        {
            if (link == null) yield break;

            if (!string.IsNullOrEmpty(link.EntityKey) && knownEntityKeys != null
                && !knownEntityKeys.Contains(link.EntityKey))
                yield return ValidationResult.Warn($"{scope}.EntityKey",
                    $"Linked entity \"{link.EntityKey}\" does not exist. Check the entity key in SYS_DEFINITIONS.",
                    CodeBrokenLink);

            if (link.HasView && knownViewKeys != null && !knownViewKeys.Contains(link.ViewKey))
                yield return ValidationResult.Warn($"{scope}.ViewKey",
                    $"Linked view \"{link.ViewKey}\" is not an active view of \"{link.EntityKey}\" — the full table is exported instead. " +
                    $"Ensure a row with that VIEW_KEY, ENTITY_KEY = \"{link.EntityKey}\" and IS_ACTIVE = true exists in SYS_EXPORT_VIEWS (refresh metadata if just added).",
                    CodeBrokenLink);
        }

        // ─────────────────────────────────────────────────────────────
        // Helpers
        // ─────────────────────────────────────────────────────────────

        private const string SyntaxHint =
            "Common causes: booleans must be lowercase true/false, every string needs quotes, and no trailing commas.";

        /// <summary>"scope.field", or just "field" when scope is empty (top-level column checks).</summary>
        private static string FieldPath(string scope, string field) =>
            string.IsNullOrEmpty(scope) ? field : $"{scope}.{field}";

        private static readonly Dictionary<Type, HashSet<string>> KeyCache = new Dictionary<Type, HashSet<string>>();

        private static readonly HashSet<string> EmptyKeys = new HashSet<string>();

        /// <summary>The JSON property names of a type (honouring [JsonProperty]), cached per type.</summary>
        private static HashSet<string> KnownKeys(Type t)
        {
            if (t == typeof(object)) return EmptyKeys;

            lock (KeyCache)
            {
                if (KeyCache.TryGetValue(t, out var cached)) return cached;

                var keys = new HashSet<string>(StringComparer.Ordinal);
                foreach (var p in t.GetProperties())
                {
                    var attr = p.GetCustomAttributes(typeof(JsonPropertyAttribute), true)
                                .Cast<JsonPropertyAttribute>().FirstOrDefault();
                    keys.Add(!string.IsNullOrEmpty(attr?.PropertyName) ? attr.PropertyName : p.Name);
                }
                KeyCache[t] = keys;
                return keys;
            }
        }

        private static string DescribeSyntaxError(JsonException ex)
        {
            if (ex is JsonReaderException re)
                return $"Invalid JSON (line {re.LineNumber}, position {re.LinePosition}).";
            return "Invalid JSON.";
        }

        /// <summary>Nearest candidate by case-insensitive edit distance within a small threshold, else null.</summary>
        private static string Nearest(string value, IEnumerable<string> candidates)
        {
            if (string.IsNullOrEmpty(value)) return null;

            string best = null;
            int bestDistance = int.MaxValue;
            string lower = value.ToLowerInvariant();

            foreach (var candidate in candidates)
            {
                int d = Levenshtein(lower, candidate.ToLowerInvariant());
                if (d < bestDistance) { bestDistance = d; best = candidate; }
            }

            int threshold = Math.Max(2, value.Length / 3);
            return bestDistance <= threshold ? best : null;
        }

        private static int Levenshtein(string a, string b)
        {
            var prev = new int[b.Length + 1];
            var cur = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) prev[j] = j;

            for (int i = 1; i <= a.Length; i++)
            {
                cur[0] = i;
                for (int j = 1; j <= b.Length; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    cur[j] = Math.Min(Math.Min(cur[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
                }
                var tmp = prev; prev = cur; cur = tmp;
            }
            return prev[b.Length];
        }
    }
}
