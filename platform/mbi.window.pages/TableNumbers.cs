namespace mbi.platform.window
{
    /// <summary>How a table writes a number whose column says nothing, and a whole one. Every window writes them the same.</summary>
    public static class TableNumbers
    {
        /// <summary>
        /// The format of a number whose column gives none: its decimals, up to ten, and no grouping (#1395). A module that
        /// writes such numbers into text, such as a span «0–10000», writes them in it, so the text reads as the cells do.
        /// </summary>
        public const string General = "0.##########";

        /// <summary>
        /// The format of a whole number a module gives its column, such as a length in mm: no decimals, and no grouping, as
        /// <see cref="General"/> (#1395). A module that writes such numbers into text writes them in it, so the
        /// text reads as the cells beside it do.
        /// </summary>
        public const string Whole = "0";
    }
}
