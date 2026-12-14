using System;
using System.Linq;

namespace mbi.platform.editing
{
    /// <summary>
    /// The one place that knows Excel's rules for the names a module gives: a sheet's and a table's. A module's input
    /// sheets (<see cref="TableSheetLayout"/>) and its result sheets (<see cref="ResultSheet"/>) both keep them, so no two
    /// places can come to disagree.
    /// </summary>
    internal static class ExcelNames
    {
        /// <summary>The longest sheet name Excel takes.</summary>
        internal const int MaxSheetName = 31;

        /// <summary>Excel compares sheet names, and table names, ignoring case.</summary>
        internal static readonly StringComparer Comparer = StringComparer.OrdinalIgnoreCase;

        private static readonly char[] ForbiddenInSheetName = { ':', '\\', '/', '?', '*', '[', ']' };

        /// <summary>
        /// Throws unless the sheet name keeps Excel's rules: 1 to 31 characters, none of : \ / ? * [ ], no apostrophe at
        /// either end, not "History".
        /// </summary>
        internal static void CheckSheetName(string sheetName, string paramName)
        {
            if (string.IsNullOrWhiteSpace(sheetName)) throw new ArgumentException("A sheet name is required.", paramName);
            if (sheetName.Length > MaxSheetName) throw new ArgumentException("A sheet name has at most 31 characters.", paramName);
            if (sheetName.IndexOfAny(ForbiddenInSheetName) >= 0)
                throw new ArgumentException("A sheet name cannot hold : \\ / ? * [ or ].", paramName);
            if (sheetName[0] == '\'' || sheetName[sheetName.Length - 1] == '\'')
                throw new ArgumentException("A sheet name cannot start or end with an apostrophe.", paramName);
            if (string.Equals(sheetName, "History", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Excel keeps the sheet name History for itself.", paramName);
        }

        /// <summary>Throws unless the table name is given and holds no white space.</summary>
        internal static void CheckTableName(string tableName, string paramName)
        {
            if (string.IsNullOrWhiteSpace(tableName) || tableName.Any(char.IsWhiteSpace))
                throw new ArgumentException("An Excel table name is required, without spaces.", paramName);
        }
    }
}
