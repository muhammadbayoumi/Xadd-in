namespace mbi.platform.window
{
    /// <summary>
    /// #1377's mock-up switch (branch mock/1377-grid-look, never merged): which option of each question the window's grid
    /// draws. The gallery's mock scenarios set it before they open the window, so one capture draws every option. Off, the
    /// grid is today's, untouched.
    /// </summary>
    public static class GridLookMock
    {
        /// <summary>False: today's grid, every switch below ignored.</summary>
        public static bool On;

        /// <summary>
        /// Q1, the values: 'A' page-filled regular in muted, derived italic in muted under an italic header, inherited
        /// italic in tertiary, one From–to column and the legend; 'B' v26 exactly (inherited regular in tertiary with a ↓);
        /// 'C' today's italics for all three, two columns, no legend.
        /// </summary>
        public static char Values = 'A';

        /// <summary>Q2: the unit after each header, «Length (mm)».</summary>
        public static bool Units = true;

        /// <summary>Q3 B: today's 40-px row header. False: none, the row's mark in its first cell.</summary>
        public static bool RowHeader;

        /// <summary>Q4: 'A' «* New zone» across the blank row; 'B' the «*» alone in its first cell.</summary>
        public static char Star = 'A';

        /// <summary>Record row 9: a number column's header on the right, over its values.</summary>
        public static bool NumberHeadersRight = true;

        /// <summary>Record row 10: the selection drawn only while the grid holds the focus or its row menu is open.</summary>
        public static bool SelectionWithFocus = true;

        /// <summary>Record row 13: the columns fill the grid's width, none narrower than its header and widest value.</summary>
        public static bool Fill = true;

        /// <summary>Stage 3, if it joins: lines between rows only, as Supabase's Table and mock A draw them.</summary>
        public static bool RowLinesOnly;

        /// <summary>Stage 3, if it joins: a light pack's headers flat in the pack's colours, as a dark pack's are.</summary>
        public static bool FlatLightHeader;

        /// <summary>
        /// Round 2, #1378's input (#1377 -7942108870): Pile types shows the core's results as read-only columns, a number with
        /// its unit in the header and the type's checks in words (#1378's recommended words, pending its answers).
        /// </summary>
        public static bool Results;

        /// <summary>
        /// Round 2, #1423 b and c: a table the window only shows (Bar schedule) has no ×, no «*» row and takes no typing.
        /// </summary>
        public static bool ResultsTable = true;

        /// <summary>Today's grid.</summary>
        public static void Today()
        {
            On = false;
            Recommended();
            On = false;
        }

        /// <summary>Every recommended option.</summary>
        public static void Recommended()
        {
            On = true;
            Values = 'A';
            Units = true;
            RowHeader = false;
            Star = 'A';
            NumberHeadersRight = true;
            SelectionWithFocus = true;
            Fill = true;
            RowLinesOnly = false;
            FlatLightHeader = false;
            Results = false;
            ResultsTable = true;
        }

        /// <summary>Whether the grid draws the A or B values (one From–to column, page-filled regular).</summary>
        public static bool NewValues => On && Values != 'C';
    }
}
