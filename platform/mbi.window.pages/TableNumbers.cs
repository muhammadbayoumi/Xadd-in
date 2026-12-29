namespace mbi.platform.window
{
    /// <summary>How a table writes a number whose column says nothing, and a whole one. Every window writes them the same.</summary>
    public static class TableNumbers
    {
        /// <summary>
        /// The format of a number whose column gives none: its decimals, up to ten, and a separator between the thousands, the
        /// owner's word (#1395). A module that writes such numbers into text, such as a span «0–10,000», writes them in it, so the text reads as the cells do.
        /// </summary>
        public const string General = "#,##0.##########";

        /// <summary>
        /// The format of a whole number a module gives its column, such as a length in mm: no decimals, and grouped as
        /// <see cref="General"/> (#1395). A module that writes such numbers into text writes them in it, so the
        /// text reads as the cells beside it do.
        /// </summary>
        public const string Whole = "#,##0";

        /// <summary>
        /// A format, or <see cref="General"/> where there is none, with no separator between the thousands: for a number that
        /// is a name, such as a pile marked 12000, and for what a copy gives.
        /// </summary>
        public static string Plain(string format) => (string.IsNullOrEmpty(format) ? General : format).Replace("#,##0", "0");
    }
}
