/* ========================================================================================================
 * FILE: BoolDisplay.cs
 * NAMESPACE: mbiXaddin.Core.Utils
 * --------------------------------------------------------------------------------------------------------
 * Pure, dependency-free canonical display for BOOL column values in the export.
 *
 * A BOOL value is "TRUE" or "FALSE" — nothing else. Only 1/0 and true/false (case-insensitive) are
 * recognized; ANY other value sets recognized=false and is returned trimmed-but-unchanged so the caller
 * can raise a data-quality warning. Yes/No (in any language) are intentionally NOT recognized.
 * Dependency-free so it is unit-tested directly under net8 (linked into Export.Tests).
 * ======================================================================================================== */

using System;

namespace mbiXaddin.Core.Utils
{
    public static class BoolDisplay
    {
        /// <summary>
        /// Returns "TRUE"/"FALSE" for a recognized boolean (1/0/true/false, case-insensitive). For any
        /// other value, sets <paramref name="recognized"/> to false and returns the trimmed raw value.
        /// </summary>
        public static string Normalize(string raw, out bool recognized)
        {
            recognized = true;
            string s = (raw ?? "").Trim();

            if (s == "1" || string.Equals(s, "true", StringComparison.OrdinalIgnoreCase)) return "TRUE";
            if (s == "0" || string.Equals(s, "false", StringComparison.OrdinalIgnoreCase)) return "FALSE";

            recognized = false;
            return s;
        }
    }
}
