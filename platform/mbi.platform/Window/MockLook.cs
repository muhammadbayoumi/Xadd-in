namespace mbi.platform.window
{
    /// <summary>MOCK ONLY (#1438's option B pictures; this file never merges): the departures the owner compares.</summary>
    public static class MockLook
    {
        /// <summary>Q1 B: concept v26's table (v26.html:698) in place of Supabase's rows.</summary>
        public static bool TableRows;

        /// <summary>Q1, Supabase as it draws them: the title cut to one line, no Detail (AdvisorPanelBody.tsx:131).</summary>
        public static bool Truncate;

        /// <summary>Q2 B: concept v26's red pill (v26.html:118, #ptabs .n) in place of B1b's sign.</summary>
        public static bool Pill;

        /// <summary>Q3 B: the counts hold Info too.</summary>
        public static bool CountInfo;

        /// <summary>Q4 B: no line for failed checks; the log only, as today.</summary>
        public static bool NoFailedLine;

        /// <summary>Back to the recommended options.</summary>
        public static void Reset() => TableRows = Truncate = Pill = CountInfo = NoFailedLine = false;
    }
}
