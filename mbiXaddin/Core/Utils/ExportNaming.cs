/* ========================================================================================================
 * FILE: ExportNaming.cs
 * NAMESPACE: mbiXaddin.Core.Utils
 * --------------------------------------------------------------------------------------------------------
 * Pure, dependency-free helpers for naming Excel sheets/tables and mapping column indices to letters,
 * used by the export pipeline (WorksheetRenderer / ExportEngine). Deliberately free of Excel interop and
 * any other dependency so it compiles under net8 and is unit-tested directly in Export.Tests (same
 * linked-source pattern as the other test projects).
 * ======================================================================================================== */

using System;

namespace mbiXaddin.Core.Utils
{
    public static class ExportNaming
    {
        // Excel forbids these characters in worksheet names.
        private static readonly char[] InvalidSheetChars = { '\\', '/', '*', '[', ']', ':', '?' };

        // Characters removed from ListObject (table) names — table names must be valid identifiers.
        private static readonly char[] InvalidTableChars = { '\\', '/', '*', '[', ']', ':', '?', '.', '!', '@', '#' };

        /// <summary>Sanitizes a worksheet name: replaces Excel-forbidden characters with '_', trims, and
        /// caps at Excel's 31-character limit. Null/blank → "Sheet".</summary>
        public static string SanitizeSheetName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "Sheet";

            foreach (char c in InvalidSheetChars)
                name = name.Replace(c, '_');

            name = name.Trim();
            return name.Length > 31 ? name.Substring(0, 31) : name;
        }

        /// <summary>Sanitizes a ListObject (table) name: spaces/dashes → '_', strips invalid characters,
        /// prefixes '_' if it starts with a digit, caps at 255 chars. Null/blank/empty → "Table1".</summary>
        public static string SanitizeTableName(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return "Table1";

            string name = key.Replace(" ", "_").Replace("-", "_");
            foreach (char c in InvalidTableChars)
                name = name.Replace(c.ToString(), "");

            if (name.Length > 0 && char.IsDigit(name[0])) name = "_" + name;
            if (name.Length > 255) name = name.Substring(0, 255);

            return string.IsNullOrEmpty(name) ? "Table1" : name;
        }

        /// <summary>Converts a 1-based column index to its Excel column letter(s): 1→A, 26→Z, 27→AA.</summary>
        public static string GetColumnLetter(int colNum)
        {
            string result = "";
            while (colNum > 0)
            {
                colNum--;
                result = (char)('A' + colNum % 26) + result;
                colNum /= 26;
            }
            return result;
        }

        /// <summary>
        /// Resolves a column's Excel header text: the view alias if present, otherwise the column's
        /// DISPLAY_HEADER, otherwise the raw attribute key. Blank (null/whitespace) alias and
        /// DISPLAY_HEADER are treated as "absent" so they correctly fall through.
        /// </summary>
        public static string ResolveHeader(string alias, string displayHeader, string attributeKey)
        {
            if (!string.IsNullOrWhiteSpace(alias)) return alias;
            if (!string.IsNullOrWhiteSpace(displayHeader)) return displayHeader;
            return attributeKey;
        }
    }
}
