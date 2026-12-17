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

        /// <summary>"(CODE)", the suffix that ends a line.</summary>
        public static string Suffix(string code) => string.IsNullOrEmpty(code) ? string.Empty : " (" + code + ")";
    }
}
