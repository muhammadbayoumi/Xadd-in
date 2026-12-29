using System.Collections.Generic;
using System.Globalization;

namespace mbi.platform.validation
{
    /// <summary>
    /// How a count is worded, in one place for every part that shows one (#1438 round 4), such as the status line's
    /// words for the issues. Grouped in the invariant culture, as the rows' own numbers are
    /// ("12,000 mm", IssueWords), so "1,234" reads the same on every machine. A count of none is left out, as a type's Checks
    /// cell leaves it out (#1378 part 2).
    /// </summary>
    public static class Counts
    {
        /// <summary>The count's figure: "1,234".</summary>
        public static string Number(int count) => Number(count, NumberFormatInfo.InvariantInfo);

        /// <summary>The count grouped with the format supplied by the window.</summary>
        public static string Number(int count, NumberFormatInfo format) => count.ToString("N0", format ?? NumberFormatInfo.InvariantInfo);

        /// <summary>The count with its word, the word plural but for one: "1 error", "1,003 warnings".</summary>
        public static string Of(int count, string word) => Number(count) + " " + (count == 1 ? word : word + "s");

        /// <summary>
        /// The Errors and the Warnings, each "N errors" as Supabase's linter tabs count them (LintPageTabs.tsx@86c813ec:24-53),
        /// joined by <paramref name="join"/>; a count of none is left out, and empty where both are none.
        /// </summary>
        public static string ErrorsAndWarnings(int errors, int warnings, string join = " · ")
        {
            var parts = new List<string>(2);
            if (errors > 0) parts.Add(Of(errors, "error"));
            if (warnings > 0) parts.Add(Of(warnings, "warning"));
            return string.Join(join, parts);
        }
    }
}
