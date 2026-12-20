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
 *
 * Config mistakes it reports (part C1 of #706, #701). Each is one FetchRowError whose Message ends with its
 * FindingCodes code; MetadataOrchestrator.LogFetchErrors logs it at Warn with the tab's name in front
 * ([GUIDE] Log.md §2.4: a config mistake the owner fixes in the sheet is Warn).
 *   • A cell that does not convert (CFG_VALUE_INVALID): the column keeps its default. An enum written as a
 *     number ("0") is refused, because .NET would read it as enum value 0 (STORAGE_STRATEGY 0 = ReplaceAll).
 *     Yes/no words are SmartConverter's (its TrueValues / FalseValues, case ignored): yes/no, y/n, 1/0,
 *     true/false, on/off, نعم/لا and more. Anything else in a yes/no column is refused. A whole-number column
 *     takes only a whole number (Arabic-Indic digits and thousands separators allowed): "1.6", "5 rows" and
 *     a value too large for the type are refused, where SmartConverter would round, strip or throw.
 *   • A sheet error shown in a cell (CFG_CELL_ERROR): #REF!, #N/A, #VALUE!, ... is read as empty.
 *   • Header: an expected column missing (CFG_COLUMN_MISSING), a column twice (CFG_COLUMN_DUPLICATE; the
 *     first is read), a column this version does not read (CFG_COLUMN_UNKNOWN). Blank headers are not reported.
 *   • A missing KEY column (CFG_KEY_COLUMN_MISSING) is not a finding but a failed fetch (FailReason): without
 *     it no row can be named or linked. Key columns are the entity's [ConfigKey] properties. Tabs 1-4 then
 *     abort the generation, so the cache is kept and not stamped; tabs 5-6 keep their cached rows.
 *   • A row with more or fewer cells than the header (CFG_ROW_SHAPE). The published TSV is not quoted, and
 *     Google writes a line break inside a cell as a space (checked 2026-12-18: '2.SchemaRule'!M35 holds
 *     "{\n    ..." and the TSV holds "{     ..."), so a row never splits on one. A row of the wrong width
 *     therefore means a damaged response; its cells are still read by position, and it is reported.
 * ======================================================================================================== */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using mbiXaddin.Core.Entities;
using mbiXaddin.Core.Logging;
using mbiXaddin.Core.Utils;

namespace mbiXaddin.Infrastructure.Services
{
    public static class TsvParser
    {
        /// <summary>The error values Google Sheets shows in a cell.</summary>
        private static readonly HashSet<string> SheetErrors = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "#REF!", "#N/A", "#VALUE!", "#DIV/0!", "#NAME?", "#NUM!", "#NULL!", "#ERROR!"
        };

        private sealed class Layout
        {
            public readonly Dictionary<int, System.Reflection.PropertyInfo> Map =
                new Dictionary<int, System.Reflection.PropertyInfo>();
            public readonly List<int> KeyIndexes = new List<int>();
            public readonly List<string> MissingKeys = new List<string>();
            public readonly List<FetchRowError> HeaderFindings = new List<FetchRowError>();
        }

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Layout>
            _layoutCache = new System.Collections.Concurrent.ConcurrentDictionary<string, Layout>();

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
            var layout = _layoutCache.GetOrAdd(cacheKey, _ => BuildLayout<T>(headers));
            var propMap = layout.Map;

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
            // this build does not know about is normal and must keep working (it is reported, not refused).
            if (propMap.Count == 0)
                return FetchResult<T>.Empty(
                    $"The response does not look like {typeof(T).Name} data — none of its " +
                    $"{headers.Length} column(s) is recognised. First column: '{Preview(headers)}'. " +
                    "A captive portal or sign-in page answering with 200 OK looks exactly like this.");

            // A renamed or deleted key column gives every row an empty key: the tab would load as nothing
            // and still be stamped fresh. Fail instead, so the cache stays last-known-good.
            if (layout.MissingKeys.Count > 0)
                return FetchResult<T>.Empty(
                    $"The {typeof(T).Name} sheet has no {string.Join(", ", layout.MissingKeys)} column " +
                    "(renamed or deleted?), so no row can be named; the cached copy is kept" +
                    FindingCodes.Suffix(FindingCodes.CfgKeyColumnMissing));

            // Copies: the layout is cached and shared, a result's errors are its own.
            foreach (var f in layout.HeaderFindings)
                result.Errors.Add(new FetchRowError
                { RowIndex = f.RowIndex, Code = f.Code, RawValue = f.RawValue, Message = f.Message });

            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line)) continue;
                int sheetRow = i + 1;

                try
                {
                    var cells = line.Split('\t');
                    var obj = new T();
                    string key = RowKey(cells, layout.KeyIndexes);

                    if (cells.Length != headers.Length)
                        result.Errors.Add(Finding(sheetRow, FindingCodes.CfgRowShape, line,
                            $"key '{key}': the row has {cells.Length} cell(s) but the header has " +
                            $"{headers.Length}; its cells are read by position and may be shifted"));

                    for (int j = 0; j < headers.Length && j < cells.Length; j++)
                    {
                        System.Reflection.PropertyInfo prop;
                        if (!propMap.TryGetValue(j, out prop)) continue;

                        string raw = cells[j]?.Trim();
                        if (string.IsNullOrEmpty(raw)) continue;

                        if (SheetErrors.Contains(raw))
                        {
                            result.Errors.Add(Finding(sheetRow, FindingCodes.CfgCellError, raw,
                                $"key '{key}', column {headers[j]}: the cell shows the sheet error {raw}; " +
                                "it is read as empty"));
                            continue;
                        }

                        object converted;
                        string expected;
                        if (TryConvert(raw, prop.PropertyType, out converted, out expected))
                        {
                            if (converted != null) prop.SetValue(obj, converted);
                        }
                        else
                        {
                            result.Errors.Add(Finding(sheetRow, FindingCodes.CfgValueInvalid, raw,
                                $"key '{key}', column {headers[j]}: '{raw}' is not {expected}; " +
                                "the column's default is kept"));
                        }
                    }

                    result.AddParsed(obj, sheetRow);
                }
                catch (Exception ex)
                {
                    result.Errors.Add(new FetchRowError
                    { RowIndex = sheetRow, Message = ex.Message, RawValue = line });
                }
            }

            return result;
        }

        private static FetchRowError Finding(int sheetRow, string code, string raw, string message) =>
            new FetchRowError
            {
                RowIndex = sheetRow,
                Code = code,
                RawValue = raw,
                Message = message + FindingCodes.Suffix(code)
            };

        /// <summary>The row's key cells joined with '/', for naming the row in a finding.</summary>
        private static string RowKey(string[] cells, List<int> keyIndexes)
        {
            var parts = new List<string>();
            foreach (int k in keyIndexes)
            {
                string v = k < cells.Length ? cells[k]?.Trim() : null;
                if (!string.IsNullOrEmpty(v) && !SheetErrors.Contains(v)) parts.Add(v);
            }
            return parts.Count > 0 ? string.Join("/", parts) : "(none)";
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

        private static Layout BuildLayout<T>(string[] headers)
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

            var keyNames = new HashSet<string>(
                byName.Where(kv => kv.Value.GetCustomAttributes(typeof(ConfigKeyAttribute), true).Length > 0)
                      .Select(kv => kv.Key),
                StringComparer.OrdinalIgnoreCase);

            var layout = new Layout();
            var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < headers.Length; i++)
            {
                string header = headers[i]?.Trim();
                if (string.IsNullOrWhiteSpace(header)) continue;

                int first;
                if (seen.TryGetValue(header, out first))
                {
                    layout.HeaderFindings.Add(Finding(1, FindingCodes.CfgColumnDuplicate, header,
                        $"column {header} appears twice (columns {first + 1} and {i + 1}); " +
                        $"column {first + 1} is read and column {i + 1} is ignored"));
                    continue;
                }
                seen[header] = i;

                if (byName.TryGetValue(header, out var p))
                {
                    layout.Map[i] = p;
                    if (keyNames.Contains(header)) layout.KeyIndexes.Add(i);
                }
                else
                {
                    layout.HeaderFindings.Add(Finding(1, FindingCodes.CfgColumnUnknown, header,
                        $"column {header} is not one this version reads; it is ignored"));
                }
            }

            foreach (var name in byName.Keys.Where(n => !seen.ContainsKey(n)))
            {
                if (keyNames.Contains(name))
                    layout.MissingKeys.Add(name);
                else
                    layout.HeaderFindings.Add(Finding(1, FindingCodes.CfgColumnMissing, name,
                        $"column {name} is missing (renamed or deleted?); every row takes its default"));
            }

            return layout;
        }

        /// <summary>
        /// Converts one non-empty cell. False when the text is not a value of the type; `expected` then
        /// says what was wanted. A config bag (a non-string class) converts to null: ConfigResolver reads it.
        /// </summary>
        private static bool TryConvert(string raw, Type targetType, out object value, out string expected)
        {
            value = null;
            Type underlying = Nullable.GetUnderlyingType(targetType) ?? targetType;

            // ── ENUM: metadata-specific handling, deliberately NOT delegated (DRY exception) ──
            // Unlike SmartConverter.ChangeType, the metadata path normalizes user-typed aliases (e.g.
            // "Boolean" → "BOOL") and accepts only a NAME. Enum.Parse also takes a number ("0") or a
            // comma list ("A, B"); both are refused here, because the number would quietly select enum value
            // 0 (STORAGE_STRATEGY 0 = ReplaceAll = delete-all). A refused cell keeps the property's declared
            // default, and the bad value stays observable instead of vanishing.
            if (underlying.IsEnum)
            {
                expected = "one of " + string.Join(", ", Enum.GetNames(underlying));
                if (underlying == typeof(EntityType))
                {
                    EntityType kind;
                    if (!EntityTypeNames.TryRead(raw, out kind)) return false;
                    value = kind;
                    return true;
                }
                string name = NormalizeEnumAlias(raw);
                if (name.IndexOf(',') >= 0 || char.IsDigit(name[0]) || name[0] == '-' || name[0] == '+')
                    return false;
                try { value = Enum.Parse(underlying, name, ignoreCase: true); }
                catch (ArgumentException) { return false; }
                return Enum.IsDefined(underlying, value);
            }

            expected = underlying == typeof(bool) ? "a yes/no value (true/false, yes/no, 1/0, نعم/لا)"
                     : "a " + underlying.Name + " value";

            // Non-string class types (config bags) are resolved later by ConfigResolver — never parsed here.
            if (underlying.IsClass && underlying != typeof(string))
                return true;

            // ── WHOLE NUMBERS: strict here, on purpose. SmartConverter's lenient path strips letters ("5 rows"
            // → 5), rounds ("1.6" → 2) and throws on overflow; a config cell that is not a whole number is a
            // mistake to report, not to guess at.
            if (underlying == typeof(int) || underlying == typeof(long))
            {
                string digits = AsciiDigits(raw);
                const NumberStyles Whole = NumberStyles.AllowLeadingSign | NumberStyles.AllowThousands;
                if (underlying == typeof(int))
                {
                    if (!int.TryParse(digits, Whole, CultureInfo.InvariantCulture, out int n)) return false;
                    value = n;
                }
                else
                {
                    if (!long.TryParse(digits, Whole, CultureInfo.InvariantCulture, out long n)) return false;
                    value = n;
                }
                return true;
            }

            // ── OTHER PRIMITIVES: shared with the data path via SmartConverter.ChangeType (DRY) ──
            // One string→type converter for string/bool/decimal/DateTime/Guid + the Convert.ChangeType
            // fallback, incl. its lenient numeric normalization (thousands separators, currency symbols).
            // It returns null for text that is not a value of the type, and may throw (an overflow); both
            // are a refusal here, never a lost row.
            try { value = SmartConverter.ChangeType(raw, underlying); }
            catch (OverflowException) { return false; }
            catch (FormatException) { return false; }
            return value != null;
        }

        /// <summary>Arabic-Indic and Extended Arabic-Indic digits as ASCII; every other character unchanged.</summary>
        private static string AsciiDigits(string raw)
        {
            var sb = new System.Text.StringBuilder(raw.Length);
            foreach (char c in raw)
            {
                if (c >= '\u0660' && c <= '\u0669') sb.Append((char)('0' + (c - '\u0660')));
                else if (c >= '\u06F0' && c <= '\u06F9') sb.Append((char)('0' + (c - '\u06F0')));
                else sb.Append(c);
            }
            return sb.ToString();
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
