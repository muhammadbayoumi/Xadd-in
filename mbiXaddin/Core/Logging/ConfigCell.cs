/* ========================================================================================================
 * FILE: ConfigCell.cs
 * NAMESPACE: mbiXaddin.Core.Logging
 * --------------------------------------------------------------------------------------------------------
 * The one way a log line names a config cell: `TAB: 'key' FIELD` ([GUIDE] Log.md §2.6, #700).
 * A validation finding (ValidationReportLogger.FormatFinding) and an icon that does not resolve (IconRef)
 * both start with it, then ` → ` and what is wrong, so the owner finds the cell the same way in either line.
 * ======================================================================================================== */

namespace mbiXaddin.Core.Logging
{
    public static class ConfigCell
    {
        /// <summary>Joins a cell's name and what is wrong with it.</summary>
        public const string Arrow = " → ";

        /// <summary>
        /// Names one cell: <c>SYS_DEFINITIONS: 'T_DIESEL' DISPLAY_NAME</c>. With no tab, the name starts at the key.
        /// </summary>
        public static string Name(string tab, string key, string field) =>
            (string.IsNullOrWhiteSpace(tab) ? string.Empty : tab + ": ") + "'" + key + "' " + field;
    }
}
