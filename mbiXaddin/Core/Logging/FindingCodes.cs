/* ========================================================================================================
 * FILE: FindingCodes.cs
 * NAMESPACE: mbiXaddin.Core.Logging
 * --------------------------------------------------------------------------------------------------------
 * The one place a log line's code is defined ([GUIDE] Log.md §2.6): AREA_PROBLEM, written once at the end
 * of the line as "(CFG_DUPLICATE_KEY)". The level says how bad a problem is; the code only names it.
 *
 * Started by part L2 of #706 with the codes L2's lines needed (#700). Part L5 moves the older codes here
 * (SystemConstants.ErrorCodes, ConfigValidator's constants) and retires the rest.
 * ======================================================================================================== */

namespace mbiXaddin.Core.Logging
{
    public static class FindingCodes
    {
        /// <summary>A config bag is valid JSON but does not read as its settings; the defaults are used.</summary>
        public const string CfgBagUnreadable = "CFG_BAG_UNREADABLE";

        /// <summary>The cached copy of a config tab could not be counted or read.</summary>
        public const string CfgCacheUnreadable = "CFG_CACHE_UNREADABLE";

        /// <summary>One cached row of a config tab could not be read back; it is skipped.</summary>
        public const string CfgCacheRowUnreadable = "CFG_CACHE_ROW_UNREADABLE";

        /// <summary>The registry built from the config could not be inspected.</summary>
        public const string CfgRegistryUnreadable = "CFG_REGISTRY_UNREADABLE";

        /// <summary>An icon name with a dot names no icon file, or the file could not be loaded; the name is then tried as an Office image id.</summary>
        public const string CfgIconNotFound = "CFG_ICON_NOT_FOUND";

        /// <summary>An icon name is no Office image id (and was not meant as a file).</summary>
        public const string CfgIconInvalid = "CFG_ICON_INVALID";

        /// <summary>A control type that cannot take an icon was given one.</summary>
        public const string CfgIconUnsupported = "CFG_ICON_UNSUPPORTED";

        // ── The config sheet parser (TsvParser, part C1 of #706, #701) ──

        /// <summary>A cell does not convert to its column's type (an enum written as a number included); the column's default is kept.</summary>
        public const string CfgValueInvalid = "CFG_VALUE_INVALID";

        /// <summary>A cell shows a sheet error (#REF!, #N/A, ...); it is read as empty.</summary>
        public const string CfgCellError = "CFG_CELL_ERROR";

        /// <summary>An expected column is not in the tab's header; every row takes that column's default.</summary>
        public const string CfgColumnMissing = "CFG_COLUMN_MISSING";

        /// <summary>A column that names or links a row (ENTITY_KEY, ...) is not in the header; the fetch fails and the cache is kept.</summary>
        public const string CfgKeyColumnMissing = "CFG_KEY_COLUMN_MISSING";

        /// <summary>The same column header appears twice; the first is read.</summary>
        public const string CfgColumnDuplicate = "CFG_COLUMN_DUPLICATE";

        /// <summary>A column header this version does not read; the column is ignored.</summary>
        public const string CfgColumnUnknown = "CFG_COLUMN_UNKNOWN";

        /// <summary>A row has more or fewer cells than the header, so its cells may be shifted.</summary>
        public const string CfgRowShape = "CFG_ROW_SHAPE";

        /// <summary>A key repeats in config tab 2, 4, 5 or 6; the first row is kept and the later ones are left out (#702).</summary>
        public const string CfgDuplicateKey = "CFG_DUPLICATE_KEY";

        // ── Data sync (ingestion) ──

        /// <summary>A data table's primary key repeats in the rows of one sync write; SQLite keeps one row (#951).</summary>
        public const string IngDuplicateKey = "ING_DUPLICATE_KEY";

        /// <summary>"(CODE)", the suffix that ends a line.</summary>
        public static string Suffix(string code) => string.IsNullOrEmpty(code) ? string.Empty : " (" + code + ")";
    }
}
