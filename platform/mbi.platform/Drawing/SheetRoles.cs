namespace mbi.platform.drawing
{
    /// <summary>
    /// The roles of what a sheet draws in paper space (#1106). The print palette gives each its weight: the frame and a
    /// table's border thick, a table's rules thin (ISO 128-20, ISO 7200).
    /// </summary>
    public static class SheetRoles
    {
        /// <summary>The frame round the drawing area.</summary>
        public const string Frame = "drawing.sheet.frame";

        /// <summary>A table's outer border.</summary>
        public const string TableBorder = "drawing.sheet.table";

        /// <summary>The lines between a table's rows and cells.</summary>
        public const string TableRule = "drawing.sheet.rule";

        /// <summary>Text on paper.</summary>
        public const string Text = "drawing.sheet.text";

        /// <summary>The lines between a grid reference's fields in the frame's margin (ISO 5457).</summary>
        public const string Grid = "drawing.sheet.grid";

        /// <summary>A block's small label and a cell's name in the sheet's right-hand column, printed gray (#1263).</summary>
        public const string BlockLabel = "drawing.sheet.label";

        /// <summary>The paper's edge, drawn on screen only (<see cref="SheetScene"/>); the PDF page is the paper itself.</summary>
        public const string Paper = "drawing.sheet.paper";

        /// <summary>
        /// A north arrow's or a scale bar's parts in <see cref="SheetScene"/>. No palette names it, so it draws in the
        /// palette's ink, as the screen and the PDF draw a symbol; only the north arrow's head shows as a 35 % wash on screen
        /// (a Solid polygon), where the PDF fills it in full ink, until #1271/#1257.
        /// </summary>
        public const string Symbol = "drawing.sheet.symbol";
    }
}
