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

        /// <summary>Export layout styles (ExportView.EXPORT_STYLE).</summary>
        public static readonly IReadOnlyList<string> ExportStyles =
            new[] { "Range", "ListObject", "Compact", "PrintReady", "Dashboard" };

        /// <summary>Ribbon button sizes (RibbonDisplayConfig.ControlSize).</summary>
        public static readonly IReadOnlyList<string> ControlSizes =
            new[] { "Large", "Regular" };

        private static readonly Regex HexColor =
            new Regex("^#([0-9a-fA-F]{6}|[0-9a-fA-F]{3})$", RegexOptions.Compiled);

        /// <summary>True if <paramref name="value"/> is a valid #RGB or #RRGGBB hex color.</summary>
        public static bool IsHexColor(string value) =>
            !string.IsNullOrEmpty(value) && HexColor.IsMatch(value);
    }
}
