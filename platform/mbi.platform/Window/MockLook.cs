using System.Collections.Generic;
using mbi.platform.validation;

namespace mbi.platform.window
{
    /// <summary>MOCK ONLY (#1438's option pictures; this file never merges): the options the owner compares.</summary>
    public static class MockLook
    {
        /// <summary>Q1 C: concept v26's table (v26.html:695-698) in place of Supabase's rows, its columns filled.</summary>
        public static bool TableRows;

        /// <summary>Q1 B: Supabase's rows as it draws them, the title cut to one line (AdvisorPanelBody.tsx@86c813ec:131-139).</summary>
        public static bool Truncate;

        /// <summary>Q1 B: one row's detail open, as Supabase's panel shows a chosen item (AdvisorPanel.tsx@86c813ec:243-266).</summary>
        public static bool Detail;

        /// <summary>The rows' drawing: the grid's own, one colour per cell, in place of the window's drawing (profile §3).</summary>
        public static bool Native;

        /// <summary>Q2 B: concept v26's red pill (v26.html:118, #ptabs .n) in place of B1b's sign.</summary>
        public static bool Pill;

        /// <summary>Q2 C: the count as Supabase's linter tabs write it, muted words under the tab's name (LintPageTabs.tsx@86c813ec:42-49).</summary>
        public static bool CountWords;

        /// <summary>Q2 C: the count's words the module gives its tab, as the tab would carry them.</summary>
        public static string TabWords;

        /// <summary>Q3 B: the counts hold Info too.</summary>
        public static bool CountInfo;

        /// <summary>Today, before #1438: no banner for failed checks; the log only.</summary>
        public static bool NoFailedLine;

        /// <summary>A press's result a state stands in for the press's own (TableGoTo's value), to draw the note it leaves.</summary>
        public static int? GoToResult;

        /// <summary>How long the list's last fill took, and how many rows it drew: the long list's measure.</summary>
        public static double LastFillMs;

        /// <summary>How many rows the list's last fill drew.</summary>
        public static int LastFillRows;

        /// <summary>Back to the recommended options.</summary>
        public static void Reset()
        {
            TableRows = Truncate = Detail = Native = Pill = CountWords = CountInfo = NoFailedLine = false;
            TabWords = null;
            GoToResult = null;
        }

        /// <summary>Q1 C's "If it stands": concept v26's words for the kind (v26.html SEV), and what an Error blocks (Finding.Blocks).</summary>
        public static string Stands(Finding finding)
        {
            if (finding.Severity == Severity.Error)
                return "Stops the outputs it feeds" + (finding.Blocks.Count == 0 ? string.Empty : ": " + string.Join(", ", finding.Blocks));
            return finding.Severity == Severity.Warning ? "Reported; the outputs are still made" : "For information";
        }

        /// <summary>Q1 C's "Source": concept v26's source for the rule (v26.html:663, RULES[...].src); none for a rule v26 does not hold.</summary>
        public static string SourceOf(string ruleId)
        {
            string source;
            return ruleId != null && Sources.TryGetValue(ruleId, out source) ? source : string.Empty;
        }

        private static readonly Dictionary<string, string> Sources = new Dictionary<string, string>
        {
            { "F-01", "Issues.cs" },
            { "K-01", "Issues.cs" },
            { "K-02", "Issues.cs" },
            { "K-03", "#231 issuecomment-7550283817 · ACI 318-19's least lap splice (Table 25.5.2.1) and least spiral lap (§25.7.3.6)" },
            { "P-01", "Issues.cs" },
            { "P-02", "Issues.cs" },
            { "P-03", "Issues.cs" },
            { "P-04", "#231 issuecomment-7517020486" },
            { "P-05", "#231 issuecomment-7516569156" },
            { "P-06", "#310 issuecomment-7747486697 · #512" },
            { "P-07", "#592 · #592 issuecomment-7769602871 · #592 issuecomment-7770199724 · #512" },
            { "S-01", "#231, issuecomment-7507302329" },
            { "V-01", "Issues.cs" },
            { "V-02", "Issues.cs" },
            { "V-03", "Issues.cs" },
            { "V-04", "Issues.cs" },
            { "V-05", "#562" },
            { "Z-01", "#231, issuecomment-7507302329" },
            { "Z-02", "Issues.cs" },
        };
    }
}
