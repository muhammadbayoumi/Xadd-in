/* ========================================================================================================
 * FILE: ConfigVocabulary.cs
 * NAMESPACE: mbiXaddin.Core.Configuration
 * --------------------------------------------------------------------------------------------------------
 * Single source of truth for the allowed string values in the JSON config bags.
 *
 * These vocabularies used to live only as scattered "Allowed: ..." doc comments on the entity properties
 * (and as inline switch cases in ExportEngine). ConfigValidator and the ETL review panel now share these
 * sets, so the accepted values can be validated and listed without drifting out of sync.
 * ======================================================================================================== */

using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace mbiXaddin.Core.Configuration
{
    /// <summary>Allowed values for the string-typed config-bag properties. See per-set summaries.</summary>
    public static class ConfigVocabulary
    {
        /// <summary>Header/footer banner styles — kept in sync with ExportEngine.ApplyBannerStyle.</summary>
        public static readonly IReadOnlyList<string> BannerStyles =
            new[] { "Note", "Source", "Warning", "Marketing", "TableHeader" };

        /// <summary>Sheet text direction (TableUxConfig.Direction).</summary>
        public static readonly IReadOnlyList<string> Directions =
            new[] { "LTR", "RTL" };

        /// <summary>Ribbon button sizes (RibbonDisplayConfig.ControlSize).</summary>
        public static readonly IReadOnlyList<string> ControlSizes =
            new[] { "Large", "Regular" };

        /// <summary>
        /// Row-filter operators (MapProcessConfig.RowFilter, "OPERATOR" or "OPERATOR:value") —
        /// kept in sync with DataIngestionService.EvaluateRowFilter's switch.
        /// </summary>
        public static readonly IReadOnlyList<string> RowFilterOperators =
            new[] { "EQ", "NEQ", "GT", "LT", "GTE", "LTE", "CONTAINS", "NOT_CONTAINS", "NOT_EMPTY", "EMPTY", "IN", "NOT_IN" };

        /// <summary>Null/error handling strategies (MapProcessConfig.NullStrategy / ErrorStrategy).</summary>
        public static readonly IReadOnlyList<string> MapStrategies =
            new[] { "Skip", "UseDefault", "Fail" };

        private static readonly Regex HexColor =
            new Regex("^#([0-9a-fA-F]{6}|[0-9a-fA-F]{3})$", RegexOptions.Compiled);

        /// <summary>True if <paramref name="value"/> is a valid #RGB or #RRGGBB hex color.</summary>
        public static bool IsHexColor(string value) =>
            !string.IsNullOrEmpty(value) && HexColor.IsMatch(value);
    }
}
