/* ========================================================================================================
 * FILE: TsvParser.cs
 * NAMESPACE: mbiXaddin.Infrastructure.Services
 * --------------------------------------------------------------------------------------------------------
 * The reflection-based TSV→entity parser for TIER-1 metadata, extracted from MetadataOrchestrator (god-class
 * decomposition #10). Pure and static: given a TSV string and a target entity type T, it maps header columns
 * to [JsonProperty]-named properties (respecting [JsonIgnore]) and converts each cell to the property type,
 * returning a FetchResult<T> with the valid rows plus per-cell/per-row errors. A genuinely invalid enum/value
 * is recorded as an error and the property is left at its declared default — NEVER silently coerced to enum
 * value 0 (which for STORAGE_STRATEGY would mean ReplaceAll = delete-all). Self-contained, so it is
 * unit-testable in isolation — see Core.Tests.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Linq;
using mbiXaddin.Core.Utils;

namespace mbiXaddin.Infrastructure.Services
{
    public static class TsvParser
    {
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string,
            Dictionary<int, System.Reflection.PropertyInfo>>
            _mapCache = new System.Collections.Concurrent.ConcurrentDictionary<string,
                Dictionary<int, System.Reflection.PropertyInfo>>();

        public static FetchResult<T> Parse<T>(string tsv) where T : class, new()
        {
            var result = new FetchResult<T>();
            if (string.IsNullOrWhiteSpace(tsv)) return result;

            var lines = tsv.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            if (lines.Length < 2) return result;

            var rawHeaders = lines[0].Split('\t');
            var headers = new string[rawHeaders.Length];
            for (int i = 0; i < rawHeaders.Length; i++)
                headers[i] = rawHeaders[i]?.Trim() ?? string.Empty;
            string cacheKey = typeof(T).FullName + "|" + string.Join("\t", headers);
            var propMap = _mapCache.GetOrAdd(cacheKey, _ => BuildPropertyMap<T>(headers));

            // A header row that matches NOTHING is not a sheet with unfamiliar columns — it is not this
            // sheet at all. Without this the loop below still runs: every cell is skipped by the
            // TryGetValue `continue`, and a blank T is added to Valid with Errors left empty. One blank
            // row per input line, reported as a clean parse.
            //
            // That is how a captive portal poisons the cache. A hotel or airport wifi answers the
            // metadata URL with 200 OK and an HTML login page; nothing checks Content-Type, so the body
            // arrives here, multi-line HTML clears the `lines.Length < 2` guard above, and ~80 blank
            // entities come back looking like a successful fetch. The callers then truncate and refill
            // TIER-1 with them and stamp a 24-hour freshness marker over the result.
            //
            // Keyed on "nothing matched", never on "something didn't match": a sheet that GAINS a column
            // this build does not know about is normal and must keep working.
            if (propMap.Count == 0)
                return FetchResult<T>.Empty(
                    $"The response does not look like {typeof(T).Name} data — none of its " +
                    $"{headers.Length} column(s) is recognised. First column: '{Preview(headers)}'. " +
                    "A captive portal or sign-in page answering with 200 OK looks exactly like this.");

            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line)) continue;

                try
                {
                    var cells = line.Split('\t');
                    var obj = new T();

                    for (int j = 0; j < headers.Length && j < cells.Length; j++)
                    {
                        System.Reflection.PropertyInfo prop;
                        if (!propMap.TryGetValue(j, out prop)) continue;

                        string raw = cells[j]?.Trim();
                        if (string.IsNullOrEmpty(raw)) continue;

                        try
                        {
                            object converted = ConvertValue(raw, prop.PropertyType);
                            if (converted != null) prop.SetValue(obj, converted);
                        }
                        catch
                        {
                            result.Errors.Add(new FetchRowError
                            {
                                RowIndex = i,
                                Message = $"Cannot convert '{raw}' to {prop.PropertyType.Name} for {prop.Name}",
                                RawValue = raw
                            });
                        }
                    }

                    result.Valid.Add(obj);
                }
                catch (Exception ex)
                {
                    result.Errors.Add(new FetchRowError
                    { RowIndex = i, Message = ex.Message, RawValue = line });
                }
            }

            return result;
        }

        /// <summary>
        /// A short, safe echo of what actually arrived, for the failure reason. Truncated because the
        /// first "column" of an HTML page is a whole tag, and the reason string is logged.
        /// </summary>
        private static string Preview(string[] headers)
        {
            string first = headers.Length > 0 ? (headers[0] ?? string.Empty) : string.Empty;
            return first.Length <= 40 ? first : first.Substring(0, 40) + "…";
        }

        private static Dictionary<int, System.Reflection.PropertyInfo> BuildPropertyMap<T>(string[] headers)
        {
            var props = typeof(T).GetProperties(
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);

            var byName = new Dictionary<string, System.Reflection.PropertyInfo>(
                StringComparer.OrdinalIgnoreCase);

            foreach (var prop in props)
            {
                // FIX 1: Skip [JsonIgnore] — these properties are resolved by ConfigResolver
                if (prop.GetCustomAttributes(typeof(Newtonsoft.Json.JsonIgnoreAttribute), false).Length > 0)
                    continue;

                var attr = prop.GetCustomAttributes(typeof(Newtonsoft.Json.JsonPropertyAttribute), false)
                               .OfType<Newtonsoft.Json.JsonPropertyAttribute>()
                               .FirstOrDefault();

                string name = attr?.PropertyName ?? prop.Name;
                byName[name] = prop;
            }

            var map = new Dictionary<int, System.Reflection.PropertyInfo>();
            for (int i = 0; i < headers.Length; i++)
            {
                string header = headers[i]?.Trim();
                if (!string.IsNullOrWhiteSpace(header) && byName.TryGetValue(header, out var p))
                    map[i] = p;
            }

            return map;
        }

        private static object ConvertValue(string raw, Type targetType)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;

            Type underlying = Nullable.GetUnderlyingType(targetType) ?? targetType;

            // ── ENUM: metadata-specific handling, deliberately NOT delegated (DRY exception) ──
            // Unlike SmartConverter.ChangeType (which silently returns null on an invalid enum for the data
            // path), the metadata path (a) normalizes user-typed aliases (e.g. "Boolean" → "BOOL") and
            // (b) lets Enum.Parse THROW on a genuinely invalid value, so Parse<T>'s per-cell catch records
            // it in FetchResult.Errors. The property is then left at its safe declared DEFAULT rather than
            // enum value 0 — which for STORAGE_STRATEGY (0=ReplaceAll) would mean delete-all. The bad
            // data-entry value stays observable instead of vanishing.
            if (underlying.IsEnum)
                return Enum.Parse(underlying, NormalizeEnumAlias(raw), ignoreCase: true);

            // Non-string class types (config bags) are resolved later by ConfigResolver — never parsed here.
            if (underlying.IsClass && underlying != typeof(string))
                return null;

            // ── PRIMITIVES: shared with the data path via SmartConverter.ChangeType (DRY) ──
            // One string→type converter for string/bool/int/decimal/DateTime/Guid + the Convert.ChangeType
            // fallback, incl. its lenient numeric normalization (thousands separators, currency symbols).
            return SmartConverter.ChangeType(raw, underlying);
        }

        /// <summary>
        /// Maps common user-typed aliases to the exact enum value name.
        /// Prevents Enum.Parse from throwing on known misspellings or alternative names.
        /// Add new aliases here as they appear in Google Sheet data entry errors.
        /// </summary>
        private static string NormalizeEnumAlias(string raw)
        {
            // ── ColumnDataType aliases ──
            // Users type "Boolean" / "String" / "Integer" / "Number" / "Float" instead of BOOL / TEXT / INT / DECIMAL
            switch (raw.ToUpperInvariant())
            {
                case "BOOLEAN": return "BOOL";
                case "STRING": return "TEXT";
                case "INTEGER": return "INT";
                case "NUMBER": return "DECIMAL";
                case "FLOAT": return "DECIMAL";
                case "DOUBLE": return "DECIMAL";
                case "VARCHAR": return "TEXT";
                case "NVARCHAR": return "TEXT";
                case "NUMERIC": return "DECIMAL";
                case "BIT": return "BOOL";
                case "CHAR": return "TEXT";

                // ── UpdateStrategy aliases ──
                case "REPLACE": return "ReplaceAll";
                case "UPSERT": return "MergeUpsert";
                case "MERGE": return "MergeUpsert";
                case "INSERT": return "Append";

                // ── No match — return original, let Enum.Parse try it ──
                default: return raw;
            }
        }
    }
}
